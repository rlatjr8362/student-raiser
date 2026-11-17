using System;
using System.Collections.Generic;
using StudentRaiser;

internal static class PriorityOrderTests
{
    private static int checks;
    private static void Check(bool value, string message)
    { checks++; if (!value) throw new Exception(message); }

    private static void Main()
    {
        for (var count = 1; count <= RunUpgradeCard.Count; count++)
        {
            var original = new List<RunUpgrade>();
            for (var index = 0; index < count; index++) original.Add((RunUpgrade)index);
            for (var from = 0; from < count; from++)
                for (var to = 0; to < count; to++)
                {
                    var order = new List<RunUpgrade>(original);
                    Check(RunPriorityOrder.Move(order, from, to) == (from != to), "Change result");
                    Check(order.Count == count && new HashSet<RunUpgrade>(order).Count == count, "Lost or duplicated card");
                    Check(order[to] == original[from], "Drop position differs from final rank");
                    for (var slot = 0; slot < count; slot++)
                        Check(order[slot] == original[RunPriorityOrder.PreviewIndex(slot, from, to)], "Preview differs from committed order");
                    Check(RunPriorityOrder.Move(order, to, from) == (from != to), "Reverse change result");
                    for (var slot = 0; slot < count; slot++) Check(order[slot] == original[slot], "Reverse did not restore order");
                }
            foreach (var pair in new[] { new[] {-1, 0}, new[] {0, -1}, new[] {count, 0}, new[] {0, count}, new[] {int.MinValue, int.MaxValue} })
            {
                var order = new List<RunUpgrade>(original);
                Check(!RunPriorityOrder.Move(order, pair[0], pair[1]), "Invalid move accepted");
                for (var slot = 0; slot < count; slot++) Check(order[slot] == original[slot], "Invalid move changed order");
            }
        }
        Check(!RunPriorityOrder.Move(null, 0, 1), "Null list accepted");
        Check(!RunPriorityOrder.Move(new List<RunUpgrade>(), 0, 0), "Empty list accepted");
        Console.WriteLine("PASS " + checks + " priority move/preview/boundary checks.");
    }
}
