using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace StudentRaiser
{
    internal static class SaveArchiveStore
    {
        private const string ArchiveKey = "StudentRaiser.SaveArchive.CurrentV1";
        private const string PreviousKey = "StudentRaiser.SaveArchive.PreviousV1";
        private const string ProfileKey = "StudentRaiser.SaveArchive.ProfileV1";
        private static bool initialized, busy;
        private static string profileId;
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void SRAccountArchiveWrite(string value);
        [DllImport("__Internal")] private static extern IntPtr SRAccountArchiveRead(int previous);
        private static string ReadBrowserArchive(int previous)
        {
            var pointer = SRAccountArchiveRead(previous);
            try { return Marshal.PtrToStringAnsi(pointer); }
            finally { Marshal.FreeHGlobal(pointer); }
        }
#endif
        internal static event Action Saved;
        internal static string LastWarning { get; private set; }
        internal static bool RequiresRestart { get; private set; }
        private static string Prefix => GamePreferences.StoragePrefix;
        private static string FilePath => Path.Combine(Application.persistentDataPath,
            GamePreferences.IsDiagnostic ? "qa-save-" + SaveArchiveCodec.Hash(Prefix).Substring(0, 16) + ".json" : "student-raiser-save-v1.json");

        internal static void Initialize()
        {
            if (initialized) return;
            initialized = true;
            // A fresh Android namespace is a whole profile. Never fill its missing fields from an older wallet.
            if (Prefix == "AndroidFresh20261111." && !HasAnyProgress(Prefix) && HasAnyProgress(""))
            {
                foreach (var key in SaveArchiveCodec.StringKeys)
                    if (PlayerPrefs.HasKey(key)) PlayerPrefs.SetString(Prefix + key, PlayerPrefs.GetString(key));
                foreach (var key in SaveArchiveCodec.IntKeys)
                    if (PlayerPrefs.HasKey(key)) PlayerPrefs.SetInt(Prefix + key, PlayerPrefs.GetInt(key));
                PlayerPrefs.Save();
            }
            // Restore an available backup only when no progress exists at all. Never silently roll a live wallet back.
            if (!HasAnyProgress(Prefix))
            {
                foreach (var archive in RecoveryCandidates())
                {
                    if (!SaveArchiveCodec.TryDecode(archive, out var payload, out _) || payload.entries.Length == 0) continue;
                    ApplyPayload(payload);
                    // The recovered snapshot may precede the last cloud revision. Require a fresh record choice.
                    ClearAccountBinding();
                    LastWarning = "기기에 남아 있던 백업에서 기록을 복구했어요.";
                    break;
                }
            }
            profileId = PlayerPrefs.GetString(Prefix + ProfileKey);
            if (!Guid.TryParse(profileId, out _))
            {
                profileId = Guid.NewGuid().ToString("D");
                PlayerPrefs.SetString(Prefix + ProfileKey, profileId);
                PlayerPrefs.Save();
            }
        }

        private static bool HasAnyProgress(string prefix)
        {
            foreach (var key in new[] { SaveArchiveCodec.WalletKey, "StudentRaiser.Knowledge.Difficulty", "StudentRaiser.Knowledge.Challenges" })
                if (PlayerPrefs.HasKey(prefix + key)) return true;
            return false;
        }

        private static IEnumerable<string> RecoveryCandidates()
        {
            yield return PlayerPrefs.GetString(Prefix + ArchiveKey);
#if UNITY_WEBGL && !UNITY_EDITOR
            // A fixed origin-level key survives /play/ path or Web build-directory changes.
            if (!GamePreferences.IsDiagnostic) yield return ReadBrowserArchive(0);
#endif
            yield return ReadFile(FilePath);
            yield return PlayerPrefs.GetString(Prefix + PreviousKey);
#if UNITY_WEBGL && !UNITY_EDITOR
            if (!GamePreferences.IsDiagnostic) yield return ReadBrowserArchive(1);
#endif
            yield return ReadFile(FilePath + ".previous");
        }

        private static string ReadFile(string path)
        {
            try { return File.Exists(path) && new FileInfo(path).Length <= SaveArchiveCodec.MaximumBytes ? File.ReadAllText(path) : null; }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return null; }
        }

        internal static string Capture()
        {
            Initialize();
            var entries = new List<SaveEntry>();
            foreach (var key in SaveArchiveCodec.StringKeys)
                if (PlayerPrefs.HasKey(Prefix + key)) entries.Add(new SaveEntry { key = key, kind = "string", text = PlayerPrefs.GetString(Prefix + key) });
            foreach (var key in SaveArchiveCodec.IntKeys)
                if (PlayerPrefs.HasKey(Prefix + key)) entries.Add(new SaveEntry { key = key, kind = "int", number = PlayerPrefs.GetInt(Prefix + key) });
            return SaveArchiveCodec.Encode(new SavePayload { profileId = profileId,
                savedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), entries = entries.ToArray() });
        }

        internal static void Record()
        {
            if (busy || RequiresRestart) return;
            Initialize();
            busy = true;
            try
            {
                var archive = Capture();
                var old = PlayerPrefs.GetString(Prefix + ArchiveKey);
                if (SaveArchiveCodec.TryDecode(old, out _, out _)) PlayerPrefs.SetString(Prefix + PreviousKey, old);
                PlayerPrefs.SetString(Prefix + ArchiveKey, archive);
                PlayerPrefs.Save();
                WriteFile(archive);
            }
            finally { busy = false; }
            Saved?.Invoke();
        }

        private static void WriteFile(string archive)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (!GamePreferences.IsDiagnostic) SRAccountArchiveWrite(archive);
#else
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                var temporary = FilePath + ".tmp";
                File.WriteAllText(temporary, archive);
                if (File.Exists(FilePath)) File.Replace(temporary, FilePath, FilePath + ".previous");
                else File.Move(temporary, FilePath);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException)
            { LastWarning = "파일 백업을 쓰지 못했어요. 기기 저장은 유지됩니다. 백업 코드를 따로 보관해 주세요."; }
#endif
        }

        internal static bool Restore(string archive, out string error)
        {
            Initialize();
            if (!SaveArchiveCodec.TryDecode(archive, out var payload, out error)) return false;
            // Keep the entire pre-restore state in a separate slot, including when the app exits midway.
            var previous = Capture();
            PlayerPrefs.SetString(Prefix + "StudentRaiser.SaveArchive.BeforeRestoreV1", previous);
            PlayerPrefs.Save();
            ApplyPayload(payload);
            profileId = payload.profileId;
            ClearAccountBinding();
            var normalized = SaveArchiveCodec.Encode(payload);
            PlayerPrefs.SetString(Prefix + PreviousKey, previous);
            PlayerPrefs.SetString(Prefix + ArchiveKey, normalized);
            PlayerPrefs.Save();
            WriteFile(normalized);
            RequiresRestart = true;
            return true;
        }

        private static void ApplyPayload(SavePayload payload)
        {
            foreach (var key in SaveArchiveCodec.StringKeys) PlayerPrefs.DeleteKey(Prefix + key);
            foreach (var key in SaveArchiveCodec.IntKeys) PlayerPrefs.DeleteKey(Prefix + key);
            foreach (var entry in payload.entries)
                if (entry.kind == "string") PlayerPrefs.SetString(Prefix + entry.key, entry.text);
                else PlayerPrefs.SetInt(Prefix + entry.key, entry.number);
            PlayerPrefs.SetString(Prefix + ProfileKey, payload.profileId);
            PlayerPrefs.Save();
        }

        internal static string BeforeRestore => PlayerPrefs.GetString(Prefix + "StudentRaiser.SaveArchive.BeforeRestoreV1");
        // Only after the old scene has unloaded and its cached writers have been destroyed.
        internal static void CompleteRuntimeRestore() => RequiresRestart = false;
        private static void ClearAccountBinding()
        {
            SetMetadata("Owner", "");
            SetMetadata("Revision", "");
            SetMetadata("Dirty", "0");
        }
        internal static string GetMetadata(string key) { Initialize(); return PlayerPrefs.GetString(Prefix + "StudentRaiser.Account." + key); }
        internal static void SetMetadata(string key, string value)
        { Initialize(); PlayerPrefs.SetString(Prefix + "StudentRaiser.Account." + key, value ?? ""); PlayerPrefs.Save(); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { initialized = busy = RequiresRestart = false; profileId = LastWarning = null; Saved = null; }
    }
}
