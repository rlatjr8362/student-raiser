using System;

namespace StudentRaiser
{
    // One page is one complete existing four-boss exam, not a minute/checkpoint of that exam.
    public sealed class NotebookPageProgress
    {
        public const int PagesPerBossSet = 20;
        public const int AvailablePages = 20;
        public const int LegacySaveCapacity = 100;
        public int Selected { get; private set; }
        public int HighestUnlocked { get; private set; }
        public int HighestCleared { get; private set; }
        public int StoredHighest { get; private set; }
        public int StoredCleared { get; private set; }
        public bool FirstSetComplete => HighestCleared >= AvailablePages;

        public NotebookPageProgress(int selected = 1, int highest = 1, int cleared = 0)
        {
            // Preserve legacy progress beyond available content for the next boss-set update.
            StoredHighest = Math.Max(1, Math.Min(LegacySaveCapacity, highest));
            StoredCleared = Math.Max(StoredHighest - 1, Math.Max(0, Math.Min(LegacySaveCapacity, cleared)));
            if (StoredCleared >= StoredHighest && StoredHighest < AvailablePages)
                StoredHighest = Math.Min(AvailablePages, StoredCleared + 1);
            HighestUnlocked = Math.Min(AvailablePages, StoredHighest);
            HighestCleared = Math.Min(AvailablePages, StoredCleared);
            Selected = Math.Max(1, Math.Min(HighestUnlocked, selected));
        }

        public bool Select(int page)
        {
            if (page < 1 || page > HighestUnlocked) return false;
            Selected = page;
            return true;
        }

        public bool Complete(int page)
        {
            if (page < 1 || page > HighestUnlocked) return false;
            HighestCleared = Math.Max(HighestCleared, page);
            StoredCleared = Math.Max(StoredCleared, page);
            var frontier = page == HighestUnlocked;
            if (frontier && HighestUnlocked < AvailablePages)
            {
                HighestUnlocked++;
                StoredHighest = Math.Max(StoredHighest, HighestUnlocked);
                if (Selected == page) Selected = HighestUnlocked;
            }
            return true;
        }

        public static int BossSet(int page) => (Math.Max(1, page) - 1) / PagesPerBossSet + 1;
        public static int PageWithinSet(int page) => (Math.Max(1, page) - 1) % PagesPerBossSet + 1;
    }
}
