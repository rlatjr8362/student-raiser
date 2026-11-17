using UnityEngine;

namespace StudentRaiser
{
    public enum DavidMichelangeloPhase { David, Transition, Michelangelo, Victory, Defeat }

    // Opt-in scene component: existing David scenes and combat scripts are unchanged.
    [DisallowMultipleComponent]
    public sealed class DavidMichelangeloEncounter : MonoBehaviour
    {
        [SerializeField] private EnemyHealth david;
        [SerializeField] private EnemyHealth michelangelo;
        [SerializeField] private PlayerHealth player;
        [SerializeField] private PencilAutoAttack attack;
        [SerializeField] private SlamImpactEffect groundEffect;
        [SerializeField, Min(0f)] private float entranceDelay = 0.9f;
        [SerializeField] private Vector2 entranceOffset = new Vector2(0f, 3.2f);

        private bool initialized;
        private float entranceRemaining;
        private Vector3 playerStart;
        private Vector3 davidStart;
        private EnemyHealth activeEnemy;

        public DavidMichelangeloPhase Phase { get; private set; }
        public PlayerHealth Player => player;
        public EnemyHealth CurrentEnemy => Phase == DavidMichelangeloPhase.Transition ? null : activeEnemy;
        public BossSlamAttack CurrentAttack => Phase == DavidMichelangeloPhase.David && david != null && activeEnemy == david
            ? david.GetComponent<BossSlamAttack>() : null;
        public MarbleEruptionAttack CurrentMarbleAttack => CurrentEnemy == null ? null : CurrentEnemy.GetComponent<MarbleEruptionAttack>();
        public bool HasEnded => Phase == DavidMichelangeloPhase.Victory || Phase == DavidMichelangeloPhase.Defeat;

        private void Start()
        {
            if (!initialized) RestartEncounter();
        }

        private void LateUpdate()
        {
            Advance(Time.deltaTime);
            if (HasEnded && Input.GetKeyDown(KeyCode.R)) RestartEncounter();
        }

        public void RestartEncounter()
        {
            if (david == null || michelangelo == null || player == null || attack == null || groundEffect == null)
            {
                Debug.LogError("StudentRaiser: 다비드 → 미켈란젤로 장면의 보스·학생·공격·이펙트 참조를 확인하세요.", this);
                enabled = false;
                return;
            }

            if (!initialized)
            {
                playerStart = player.transform.position;
                davidStart = david.transform.position;
                initialized = true;
            }

            attack.enabled = false; // Disabling clears every projectile from the previous phase.
            StopBoss(david);
            StopBoss(michelangelo);
            michelangelo.gameObject.SetActive(false);
            player.transform.position = playerStart;
            player.ResetHealth();
            david.transform.position = davidStart;
            ActivateBoss(david);
            attack.SetTarget(david);
            attack.RestartEncounter();
            attack.enabled = true;
            entranceRemaining = 0f;
            activeEnemy = david;
            Phase = DavidMichelangeloPhase.David;
            groundEffect.Clear();
        }

        // Runs after damage updates so the first death never displays a victory panel.
        public void Advance(float deltaTime)
        {
            if (!initialized || HasEnded) return;
            if (!player.IsAlive)
            {
                attack.enabled = false;
                StopBoss(david);
                StopBoss(michelangelo);
                groundEffect.Clear();
                Phase = DavidMichelangeloPhase.Defeat;
                return;
            }

            switch (Phase)
            {
                case DavidMichelangeloPhase.David:
                    if (david.IsAlive) return;
                    StopBoss(david);
                    david.gameObject.SetActive(false);
                    attack.enabled = false;
                    attack.SetTarget(null);
                    groundEffect.Clear();
                    entranceRemaining = Mathf.Max(0f, entranceDelay);
                    Phase = DavidMichelangeloPhase.Transition;
                    break;
                case DavidMichelangeloPhase.Transition:
                    entranceRemaining -= Mathf.Max(0f, deltaTime);
                    if (entranceRemaining > 0f) return;
                    michelangelo.transform.position = player.transform.position
                        + new Vector3(entranceOffset.x, entranceOffset.y, 0f);
                    ActivateBoss(michelangelo);
                    attack.SetTarget(michelangelo);
                    attack.RestartEncounter();
                    attack.enabled = true;
                    activeEnemy = michelangelo;
                    Phase = DavidMichelangeloPhase.Michelangelo;
                    break;
                case DavidMichelangeloPhase.Michelangelo:
                    if (michelangelo.IsAlive) return;
                    attack.enabled = false;
                    StopBoss(michelangelo);
                    groundEffect.Clear();
                    Phase = DavidMichelangeloPhase.Victory;
                    break;
            }
        }

        private void ActivateBoss(EnemyHealth boss)
        {
            boss.gameObject.SetActive(true);
            boss.ResetHealth();
            var slam = boss.GetComponent<BossSlamAttack>();
            // The iron-ball slam belongs to David; cloned components must stay disabled on other bosses.
            if (slam != null && boss != david) slam.enabled = false;
            var chase = boss.GetComponent<BossChase>();
            if (chase != null)
            {
                chase.SetTarget(player.transform);
                chase.enabled = true;
                chase.PausePursuit(false);
            }
            if (slam != null && boss == david)
            {
                slam.Bind(player, groundEffect);
                slam.enabled = true;
                slam.ResetAttack();
            }
            var marble = boss.GetComponent<MarbleEruptionAttack>();
            if (marble != null)
            {
                marble.enabled = true;
                marble.ResetAttack();
            }
        }

        private static void StopBoss(EnemyHealth boss)
        {
            if (boss == null) return;
            var marble = boss.GetComponent<MarbleEruptionAttack>();
            if (marble != null)
            {
                marble.CancelAttack();
                marble.enabled = false;
            }
            var slam = boss.GetComponent<BossSlamAttack>();
            if (slam != null)
            {
                slam.ResetAttack();
                slam.enabled = false;
            }
            var chase = boss.GetComponent<BossChase>();
            if (chase == null) return;
            chase.PausePursuit(true);
            chase.enabled = false;
        }
    }
}
