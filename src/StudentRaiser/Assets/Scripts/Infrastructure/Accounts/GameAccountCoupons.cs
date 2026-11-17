using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

namespace StudentRaiser
{
    public sealed partial class GameAccountService
    {
        [Serializable] private sealed class CouponRequest { public string code, requestId, archive; public long expectedRevision; }
        [Serializable] private sealed class CouponReply
        {
            public string status, code, archive;
            public long pocketMoney, gearStones, revision, updated;
        }
        [Serializable] private sealed class CouponFailure { public string error; }
        internal bool RedeemingCoupon { get; private set; }

        internal bool RedeemCoupon(string code, SurvivalPermanentProgression permanent, Action<string> completed, out string error)
        {
            error = !Configured ? "계정 연결을 준비 중이에요.\n로그인 서비스 연결 후 사용할 수 있어요."
                : !SignedIn ? "계정당 한 번만 받을 수 있어요.\n먼저 계정에 로그인해 주세요."
                : Busy ? "계정 작업을 마친 뒤 다시 등록해 주세요."
                : NeedsChoice || !linked ? "계정 관리에서 이어 할 기록을 먼저 선택해 주세요."
                : SaveArchiveStore.RequiresRestart ? "복원한 기록을 적용하려면 게임을 다시 실행해 주세요." : null;
            if (error != null) return false;
            if (permanent == null || !permanent.PrepareCouponSave())
            { error = "설정 화면에서 쿠폰을 다시 등록해 주세요."; return false; }
            StartCoroutine(RedeemCouponFlow(code.Trim().ToUpperInvariant(), permanent, completed));
            return true;
        }

        private IEnumerator RedeemCouponFlow(string code, SurvivalPermanentProgression permanent, Action<string> completed)
        {
            Busy = RedeemingCoupon = true;
            try
            {
                var input = new CouponRequest { code = code, requestId = Guid.NewGuid().ToString("D"),
                    expectedRevision = revision, archive = SaveArchiveStore.Capture() };
                CouponReply reply = null;
                for (var attempt = 0; attempt < 2; attempt++)
                {
                    using var request = Request("POST", "/v1/coupons/redeem", input);
                    yield return request.SendWebRequest();
                    if (request.result == UnityWebRequest.Result.Success)
                    { reply = Parse<CouponReply>(request.downloadHandler.text); break; }
                    // Reuse the same request ID if a response is lost after the server commits.
                    if ((request.responseCode == 0 || request.responseCode >= 500) && attempt == 0) continue;
                    var failure = Parse<CouponFailure>(request.downloadHandler.text)?.error;
                    if (request.responseCode == 401)
                    { NetworkFailure(request); completed("로그인이 만료됐어요. 다시 로그인해 주세요."); yield break; }
                    if (failure == "coupon_invalid") { completed("사용할 수 없는 쿠폰 코드예요. 코드를 확인해 주세요."); yield break; }
                    if (failure == "coupon_wallet_full") { completed("보유 재화가 한도에 가까워 보상을 받을 수 없어요."); yield break; }
                    linked = false;
                    yield return FetchCloud();
                    completed(failure == "coupon_already_redeemed" ? "이 계정에서 이미 사용한 쿠폰이에요."
                        : failure == "save_conflict" ? "다른 기기에서 기록이 바뀌었어요.\n계정 관리에서 기록을 확인해 주세요."
                        : "등록 결과를 확인하지 못했어요.\n계정 기록을 확인한 뒤 다시 시도해 주세요.");
                    yield break;
                }
                if (reply == null || reply.status != "redeemed" || reply.code != code || reply.revision != revision + 1
                    || permanent == null
                    || !CouponSaveSnapshot.Matches(input.archive, SaveArchiveStore.Capture())
                    || !permanent.ApplyCouponReward(reply.archive, reply.pocketMoney, reply.gearStones))
                {
                    linked = false;
                    yield return FetchCloud();
                    completed("계정에 저장된 쿠폰 지급 기록을 확인해 주세요.\n계정 관리에서 이어 할 기록을 선택할 수 있어요.");
                    yield break;
                }
                revision = reply.revision;
                remote = new SaveReply { hasSave = true, revision = revision, updated = reply.updated, archive = reply.archive };
                linked = true; NeedsChoice = dirty = false;
                SaveArchiveStore.SetMetadata("Owner", session.accountId);
                SaveArchiveStore.SetMetadata("Revision", revision.ToString());
                SaveArchiveStore.SetMetadata("Dirty", "0");
                nextUpload = Time.realtimeSinceStartup + 30;
                Message = "쿠폰 보상과 기록을 계정에 저장했어요.";
                completed($"쿠폰 등록 완료!\n용돈 +{reply.pocketMoney:N0} · 강화석 +{reply.gearStones:N0}");
            }
            finally { Busy = RedeemingCoupon = false; }
        }

    }
}
