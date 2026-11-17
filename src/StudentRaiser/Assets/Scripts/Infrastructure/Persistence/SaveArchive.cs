using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace StudentRaiser
{
    // Portable progress only. Authentication tokens and server credentials never belong here.
    [Serializable] internal sealed class SaveEntry
    {
        public string key;
        public string kind;
        public string text;
        public int number;
    }

    [Serializable] internal sealed class SavePayload
    {
        public string profileId;
        public long savedAt;
        public SaveEntry[] entries;
    }

    [Serializable] internal sealed class SaveArchive
    {
        public string format = "student-raiser-save";
        public int version = 1;
        public string payload;
        public string checksum;
    }

    internal static class SaveArchiveCodec
    {
        internal const int MaximumBytes = 524288;
        internal const string WalletKey = "StudentRaiser.Knowledge.PermanentProgression";
        internal static readonly string[] StringKeys =
        {
            WalletKey, "StudentRaiser.Knowledge.AutoEnhance", "StudentRaiser.Knowledge.Challenges",
            "StudentRaiser.Knowledge.Difficulty", "StudentRaiser.Knowledge.StartingLoadoutV1",
            "StudentRaiser.Knowledge.UpgradePriority"
        };
        internal static readonly string[] IntKeys =
        {
            "StudentRaiser.Knowledge.CombatBuild", "StudentRaiser.Knowledge.AutoSkillSelection",
            "StudentRaiser.CombatAudioMuted", "StudentRaiser.CombatAudioAttenuation",
            "StudentRaiser.MusicMuted", "StudentRaiser.MusicAttenuation",
            "StudentRaiser.UseOriginalCombatEffects.SelectedV1", "StudentRaiser.HideMonsterHealthBars",
            "StudentRaiser.NotebookOpening.ApprovedSeenV1", "StudentRaiser.FrameRate",
            "StudentRaiser.Joystick.Fixed", "StudentRaiser.Joystick.X", "StudentRaiser.Joystick.Y"
        };

        internal static string Hash(string value)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-", "").ToLowerInvariant();
        }

        internal static string Encode(SavePayload payload)
        {
            var json = JsonUtility.ToJson(payload);
            return JsonUtility.ToJson(new SaveArchive { payload = json, checksum = Hash(json) });
        }

        internal static bool TryDecode(string input, out SavePayload payload, out string error)
        {
            payload = null;
            error = "백업을 읽을 수 없어요. 전체 코드를 다시 붙여 넣어 주세요.";
            try
            {
                if (string.IsNullOrWhiteSpace(input) || input.Length > MaximumBytes * 2) return false;
                var json = input.Trim();
                if (json.StartsWith("SR1:", StringComparison.Ordinal))
                    json = Encoding.UTF8.GetString(Convert.FromBase64String(json.Substring(4)));
                if (Encoding.UTF8.GetByteCount(json) > MaximumBytes) return false;
                var archive = JsonUtility.FromJson<SaveArchive>(json);
                if (archive == null || archive.format != "student-raiser-save" || archive.version != 1
                    || string.IsNullOrEmpty(archive.payload) || archive.checksum != Hash(archive.payload)) return false;
                var candidate = JsonUtility.FromJson<SavePayload>(archive.payload);
                if (candidate == null || !Guid.TryParseExact(candidate.profileId, "D", out _) || candidate.savedAt < 0
                    || candidate.entries == null || candidate.entries.Length > StringKeys.Length + IntKeys.Length) return false;
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var entry in candidate.entries)
                {
                    if (entry == null || string.IsNullOrEmpty(entry.key) || !seen.Add(entry.key)) return false;
                    if (entry.kind == "string" && Array.IndexOf(StringKeys, entry.key) >= 0)
                    {
                        if (entry.text == null || entry.text.Length > 262144) return false;
                        if (entry.key == WalletKey)
                        {
                            // Refuse newer gameplay schemas before an older client can discard their fields.
                            var wallet = JsonUtility.FromJson<WalletVersion>(entry.text);
                            if (wallet == null || wallet.saveVersion < 0 || wallet.saveVersion > 13)
                            { error = "이 기록은 더 최신 게임에서 저장됐어요. 게임을 업데이트한 뒤 복원해 주세요."; return false; }
                        }
                    }
                    else if (entry.kind != "int" || Array.IndexOf(IntKeys, entry.key) < 0) return false;
                }
                payload = candidate;
                error = null;
                return true;
            }
            catch (Exception ex) when (ex is ArgumentException || ex is FormatException || ex is OverflowException)
            { return false; }
        }

        internal static string ToCode(string archive) => "SR1:" + Convert.ToBase64String(Encoding.UTF8.GetBytes(archive));
        [Serializable] private sealed class WalletVersion { public int saveVersion; }
    }
}
