using System;

namespace StudentRaiser
{
    public enum SlamPhase { Idle, Prepare, Swing, Impact, Recovery }

    // Independent of rendering: entering Impact is the single contact event for damage and effects.
    public sealed class SlamAttackTimeline
    {
        private readonly float prepare;
        private readonly float swing;
        private readonly float impact;
        private readonly float recovery;
        private float remaining;

        public event Action<SlamPhase> PhaseEntered;
        public SlamPhase Phase { get; private set; }
        public bool IsActive => Phase != SlamPhase.Idle;
        public float Progress => IsActive ? 1f - remaining / Duration(Phase) : 0f;

        public SlamAttackTimeline(float prepare, float swing, float impact, float recovery)
        {
            this.prepare = Math.Max(0.01f, prepare);
            this.swing = Math.Max(0.01f, swing);
            this.impact = Math.Max(0.01f, impact);
            this.recovery = Math.Max(0.01f, recovery);
        }

        public bool Begin()
        {
            if (IsActive) return false;
            Enter(SlamPhase.Prepare);
            return true;
        }

        public void Advance(float deltaTime)
        {
            if (!(deltaTime > 0f)) return;
            while (IsActive && deltaTime >= remaining)
            {
                deltaTime -= remaining;
                Enter(Phase == SlamPhase.Recovery ? SlamPhase.Idle : (SlamPhase)((int)Phase + 1));
            }
            if (IsActive) remaining -= deltaTime;
        }

        public void Cancel()
        {
            Phase = SlamPhase.Idle;
            remaining = 0f;
        }

        private void Enter(SlamPhase phase)
        {
            Phase = phase;
            remaining = Duration(phase);
            PhaseEntered?.Invoke(phase);
        }

        private float Duration(SlamPhase phase)
        {
            switch (phase)
            {
                case SlamPhase.Prepare: return prepare;
                case SlamPhase.Swing: return swing;
                case SlamPhase.Impact: return impact;
                case SlamPhase.Recovery: return recovery;
                default: return 0f;
            }
        }
    }
}
