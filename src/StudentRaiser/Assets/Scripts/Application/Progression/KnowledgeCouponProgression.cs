using System;
using UnityEngine;

namespace StudentRaiser
{
    public sealed partial class SurvivalPermanentProgression
    {
        internal bool PrepareCouponSave()
        {
            if (!CanTransact) return false;
            // Fresh profiles may not have written their fully normalized wallet yet.
            SaveWallet(wallet);
            return true;
        }

        internal bool ApplyCouponReward(string archive, long money, long stones)
        {
            if (!isActiveAndEnabled || money < 0 || stones < 0 || wallet.pocketMoney > long.MaxValue - money
                || wallet.gearStones > long.MaxValue - stones || !SaveArchiveCodec.TryDecode(archive, out var payload, out _)) return false;
            foreach (var entry in payload.entries)
            {
                if (entry.key != SaveKey || entry.kind != "string") continue;
                try
                {
                    var next = JsonUtility.FromJson<Wallet>(entry.text);
                    if (next.saveVersion != SaveVersion || next.pocketMoney != wallet.pocketMoney + money
                        || next.gearStones != wallet.gearStones + stones) return false;
                    var unchanged = next;
                    unchanged.pocketMoney = wallet.pocketMoney;
                    unchanged.gearStones = wallet.gearStones;
                    // Only the two balances may change; preserve all local growth and equipment.
                    if (JsonUtility.ToJson(unchanged) != JsonUtility.ToJson(wallet)) return false;
                    SaveWallet(next);
                    return true;
                }
                catch (ArgumentException) { return false; }
            }
            return false;
        }
    }
}
