namespace StudentRaiser
{
    public sealed partial class SurvivalWaveDirector
    {
        internal RunDamageReport DamageReport { get; } = new RunDamageReport();

        private void CompleteDamageReport()
        {
            var run = GetComponent<SurvivalRunProgression>();
            if (run != null)
            {
                foreach (var source in RunBuildRules.Weapons)
                    if (run.GetRank(source) > 0) DamageReport.Include(source);
                if (run.GetRank(RunUpgrade.Ricochet) > 0) DamageReport.Include(RunUpgrade.Ricochet);
                if (run.GetRank(RunUpgrade.HealingPulse) > 0) DamageReport.Include(RunUpgrade.HealingPulse);
            }
            DamageReport.Complete(Elapsed);
        }
    }
}
