namespace StudentRaiser
{
    internal enum AccountSyncAction { KeepLocal, SaveFirstRecord, LoadAccount, ChooseRecord }

    internal static class AccountSyncPolicy
    {
        internal static AccountSyncAction AfterFetch(bool automatic, bool hasCloudSave,
            bool sameAccount, bool sameRevision, bool hasLocalChanges)
        {
            if (hasCloudSave && sameAccount && sameRevision) return AccountSyncAction.KeepLocal;
            if (!automatic) return AccountSyncAction.ChooseRecord;
            if (!hasCloudSave) return AccountSyncAction.SaveFirstRecord;
            if (sameAccount && hasLocalChanges) return AccountSyncAction.ChooseRecord;
            return AccountSyncAction.LoadAccount;
        }
    }
}
