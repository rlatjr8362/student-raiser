using System;
using StudentRaiser;

public static class AccountSyncPolicyTests
{
    public static int Main()
    {
        var checks = 0;
        void Check(AccountSyncAction actual, AccountSyncAction expected, string reason)
        { checks++; if (actual != expected) throw new Exception(reason); }
        Check(AccountSyncPolicy.AfterFetch(true, true, false, false, false), AccountSyncAction.LoadAccount, "New device must load account automatically");
        Check(AccountSyncPolicy.AfterFetch(true, true, false, false, true), AccountSyncAction.LoadAccount, "Guest progress must not force additional login clicks");
        Check(AccountSyncPolicy.AfterFetch(true, true, true, false, false), AccountSyncAction.LoadAccount, "Newer cloud record must load when local progress is clean");
        Check(AccountSyncPolicy.AfterFetch(true, true, true, false, true), AccountSyncAction.ChooseRecord, "Offline divergence must preserve both records");
        foreach (var automatic in new[] { false, true })
            foreach (var dirty in new[] { false, true })
                Check(AccountSyncPolicy.AfterFetch(automatic, true, true, true, dirty), AccountSyncAction.KeepLocal, "Matching revision must retain newest local progress without reload");
        foreach (var owner in new[] { false, true })
            foreach (var dirty in new[] { false, true })
                Check(AccountSyncPolicy.AfterFetch(true, false, owner, false, dirty), AccountSyncAction.SaveFirstRecord, "First account record must be saved automatically");
        foreach (var owner in new[] { false, true })
            foreach (var exists in new[] { false, true })
                Check(AccountSyncPolicy.AfterFetch(false, exists, owner, false, true), AccountSyncAction.ChooseRecord, "Upload/coupon conflict fetch must never overwrite or recursively upload");
        Console.WriteLine("PASS: " + checks + " automatic login sync policy cases.");
        return 0;
    }
}
