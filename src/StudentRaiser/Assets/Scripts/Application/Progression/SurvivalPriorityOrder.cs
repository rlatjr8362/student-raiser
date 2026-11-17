namespace StudentRaiser
{
    public sealed partial class SurvivalRunProgression
    {
        public bool MovePriorityTo(int from, int to)
        {
            if (!EditingPriority || !RunPriorityOrder.Move(priority, from, to)) return false;
            SortOffer();
            GamePreferences.SetString(PriorityKey, string.Join(",", priority));
            GamePreferences.Save();
            return true;
        }
    }
}
