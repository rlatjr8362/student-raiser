using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace StudentRaiser
{
    // Keep bearer credentials out of PlayerPrefs and portable game backups.
    internal static class GameAccountSessionVault
    {
        private static string memory;
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void SRAccountSessionWrite(string value);
        [DllImport("__Internal")] private static extern IntPtr SRAccountSessionRead();
#endif
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [StructLayout(LayoutKind.Sequential)] private struct Blob { public int length; public IntPtr data; }
        [DllImport("crypt32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CryptProtectData(ref Blob input, IntPtr description, IntPtr entropy,
            IntPtr reserved, IntPtr prompt, int flags, out Blob output);
        [DllImport("crypt32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CryptUnprotectData(ref Blob input, IntPtr description, IntPtr entropy,
            IntPtr reserved, IntPtr prompt, int flags, out Blob output);
        [DllImport("kernel32.dll")] private static extern IntPtr LocalFree(IntPtr pointer);

        private static byte[] Protect(byte[] bytes, bool encrypt)
        {
            var input = new Blob { length = bytes.Length, data = Marshal.AllocHGlobal(bytes.Length) };
            Blob output = default;
            try
            {
                Marshal.Copy(bytes, 0, input.data, bytes.Length);
                var success = encrypt ? CryptProtectData(ref input, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 1, out output)
                    : CryptUnprotectData(ref input, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 1, out output);
                if (!success) throw new IOException("Session protection unavailable.");
                var result = new byte[output.length];
                Marshal.Copy(output.data, result, 0, output.length);
                return result;
            }
            finally { Marshal.FreeHGlobal(input.data); if (output.data != IntPtr.Zero) LocalFree(output.data); }
        }
#endif

        internal static void Write(string value)
        {
            memory = value ?? "";
            try
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                using var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = unity.GetStatic<AndroidJavaObject>("currentActivity");
                using var vault = new AndroidJavaClass("com.studentraiser.accounts.SessionVault");
                vault.CallStatic("write", activity, memory);
#elif UNITY_WEBGL && !UNITY_EDITOR
                SRAccountSessionWrite(memory);
#elif UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                var path = Path.Combine(Application.persistentDataPath, "account-session-v1.bin");
                if (memory.Length == 0) { if (File.Exists(path)) File.Delete(path); }
                else
                {
                    Directory.CreateDirectory(Application.persistentDataPath);
                    File.WriteAllBytes(path, Protect(Encoding.UTF8.GetBytes(memory), true));
                }
#endif
            }
            catch (Exception) { Debug.LogWarning("자동 로그인 정보를 보관하지 못했어요. 다음 실행에서 다시 로그인해 주세요."); }
        }

        internal static string Read()
        {
            try
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                using var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = unity.GetStatic<AndroidJavaObject>("currentActivity");
                using var vault = new AndroidJavaClass("com.studentraiser.accounts.SessionVault");
                return vault.CallStatic<string>("read", activity);
#elif UNITY_WEBGL && !UNITY_EDITOR
                // Return value is allocated by the JS plugin and owned by this call.
                var pointer = SRAccountSessionRead();
                try { return Marshal.PtrToStringAnsi(pointer); }
                finally { Marshal.FreeHGlobal(pointer); }
#elif UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                var path = Path.Combine(Application.persistentDataPath, "account-session-v1.bin");
                return File.Exists(path) ? Encoding.UTF8.GetString(Protect(File.ReadAllBytes(path), false)) : "";
#else
                return memory ?? "";
#endif
            }
            catch (Exception) { return ""; }
        }
    }
}
