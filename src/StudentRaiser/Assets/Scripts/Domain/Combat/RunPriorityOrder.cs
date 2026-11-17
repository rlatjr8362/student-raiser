using System.Collections.Generic;

namespace StudentRaiser
{
    // A destination is the final rank, including when moving down the list.
    public static class RunPriorityOrder
    {
        public static bool Move(List<RunUpgrade> order, int from, int to)
        {
            if (order == null || from < 0 || to < 0 || from >= order.Count || to >= order.Count || from == to)
                return false;
            var item = order[from];
            order.RemoveAt(from);
            order.Insert(to, item);
            return true;
        }

        // Show the proposed order without changing or saving the player's list during a drag.
        public static int PreviewIndex(int slot, int from, int to)
        {
            if (slot == to) return from;
            if (from < to && slot >= from && slot < to) return slot + 1;
            if (from > to && slot > to && slot <= from) return slot - 1;
            return slot;
        }
    }
}
