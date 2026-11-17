using System;

namespace StudentRaiser
{
    internal static class CouponSaveSnapshot
    {
        internal static bool Matches(string before, string after)
        {
            if (!SaveArchiveCodec.TryDecode(before, out var a, out _) || !SaveArchiveCodec.TryDecode(after, out var b, out _)
                || a.profileId != b.profileId || a.entries.Length != b.entries.Length) return false;
            // A background save changes timestamps without changing progress.
            foreach (var entry in a.entries)
            {
                var match = Array.Find(b.entries, other => other.key == entry.key);
                if (match == null || match.kind != entry.kind || match.text != entry.text || match.number != entry.number) return false;
            }
            return true;
        }
    }
}
