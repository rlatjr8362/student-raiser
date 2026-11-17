using UnityEngine;

namespace StudentRaiser
{
    public enum ScienceBossPhase { Dormant, Oppenheimer, Einstein, Victory, Defeat }

    [DisallowMultipleComponent]
    public sealed class ScienceBossSequence : MonoBehaviour
    {
        [SerializeField] private PlayerHealth player;
        [SerializeField] private PencilAutoAttack weapon;
        [SerializeField] private EnemyHealth oppenheimer;
        [SerializeField] private EnemyHealth einstein;
        public ScienceBossPhase Phase { get; private set; }
        internal EnemyHealth OppenheimerEnemy => oppenheimer;
        internal EnemyHealth EinsteinEnemy => einstein;
        public bool HasStarted => Phase != ScienceBossPhase.Dormant;
        public bool HasEnded => Phase == ScienceBossPhase.Victory || Phase == ScienceBossPhase.Defeat;
        public EnemyHealth CurrentEnemy => Phase == ScienceBossPhase.Oppenheimer ? oppenheimer
            : Phase == ScienceBossPhase.Einstein ? einstein : null;
        public string CurrentName => Phase == ScienceBossPhase.Oppenheimer ? "오펜하이머" : "아인슈타인";
        public string CurrentSkill => Phase == ScienceBossPhase.Oppenheimer
            ? oppenheimer.GetComponent<OppenheimerCriticalChainAttack>().SkillName
            : Phase == ScienceBossPhase.Einstein ? einstein.GetComponent<EinsteinTimeAttack>().SkillName : "";

        public void ResetSequence()
        {
            Hide(oppenheimer); Hide(einstein);
            Phase = ScienceBossPhase.Dormant;
        }

        public void BeginSequence()
        {
            if (HasStarted || player == null || !player.IsAlive) return;
            Phase = ScienceBossPhase.Oppenheimer;
            Activate(oppenheimer);
        }

        public void Advance()
        {
            if (!HasStarted || HasEnded) return;
            if (!player.IsAlive) { StopSequence(false); return; }
            if (CurrentEnemy.IsAlive) return;
            if (Phase == ScienceBossPhase.Oppenheimer)
            {
                Hide(oppenheimer);
                Phase = ScienceBossPhase.Einstein;
                Activate(einstein);
            }
            else StopSequence(true);
        }

        public void StopSequence(bool victory)
        {
            if (!HasStarted) return;
            if (weapon != null) weapon.enabled = false;
            Hide(oppenheimer); Hide(einstein);
            Phase = victory ? ScienceBossPhase.Victory : ScienceBossPhase.Defeat;
        }

        private void Activate(EnemyHealth boss)
        {
            weapon.enabled = false;
            boss.transform.position = player.transform.position + Vector3.up * 4.1f;
            boss.gameObject.SetActive(true);
            boss.ResetHealth();
            var chase = boss.GetComponent<BossChase>();
            chase.SetTarget(player.transform); chase.SetTargetOffset(Vector2.zero);
            chase.enabled = true; chase.PausePursuit(false);
            if (boss.TryGetComponent(out OppenheimerCriticalChainAttack critical)) { critical.enabled = true; critical.ResetAttack(); }
            if (boss.TryGetComponent(out EinsteinTimeAttack time)) { time.enabled = true; time.ResetAttack(); }
            weapon.SetTarget(boss);
            weapon.RestartEncounter();
            weapon.enabled = true;
        }

        private static void Hide(EnemyHealth boss)
        {
            if (boss == null) return;
            if (boss.TryGetComponent(out OppenheimerCriticalChainAttack critical)) { critical.CancelAttack(); critical.enabled = false; }
            if (boss.TryGetComponent(out EinsteinTimeAttack time)) { time.CancelAttack(); time.enabled = false; }
            boss.gameObject.SetActive(false);
        }

        private void OnDisable() { if (HasStarted && !HasEnded) StopSequence(false); }
    }
}
