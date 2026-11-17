using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StudentRaiser
{
    [DefaultExecutionOrder(200)]
    public sealed partial class SurvivalWaveDirector : MonoBehaviour, IEnemyTargetProvider
    {
        [SerializeField] private PlayerHealth player;
        [SerializeField] private PencilAutoAttack weapon;
        [SerializeField] private Camera arenaCamera;
        [SerializeField] private SurvivalMob mobPrefab;
        [SerializeField] private Sprite[] mobSprites = new Sprite[10];
        [SerializeField] private SurvivalSpawnMode spawnMode;
        [SerializeField, Min(0.1f)] private float sequentialSpawnInterval = 1f;
        [SerializeField] private EnemyHealth miniBoss;
        [SerializeField] private EnemyHealth mainBoss;
        [SerializeField] private DavidMichelangeloEncounter bossEncounter;
        [SerializeField] private ScienceBossSequence scienceBosses;
        [SerializeField] private SlamImpactEffect slamEffect;
        [SerializeField, Min(1)] private int maximumMobs = 64;
        [SerializeField, Min(0.1f)] private float miniBossAtSeconds = 300f;
        [SerializeField] private bool twentyMinuteExam;
        [SerializeField] private int randomSeed = 917;

        private readonly List<SurvivalMob> active = new List<SurvivalMob>(64);
        private readonly Queue<SurvivalMob> pool = new Queue<SurvivalMob>();
        private SurvivalWaveClock clock;
        private System.Random random;
        private SurvivalMobSequence sequence;
        private Vector3 playerStart;
        private bool initialized;
        private int created;
        private float spawnRemaining;
        private SurvivalRunProgression runBuildProgression;
        private float contactCooldown;
        private KnowledgeChallengeProgression challenges;
        private EnemyHealth soloBoss;
        private KnowledgeChallenge soloChallenge;
        private int nextExamCheckpoint;
        private int examStage;
        private bool timedMainExam;
        private int examPackPhase;
        private int examPackIndex;

        public SurvivalPhase Phase => timedMainExam || soloBoss != null ? (clock == null ? SurvivalPhase.Waves : clock.Phase)
            : scienceBosses != null && scienceBosses.HasStarted && !scienceBosses.HasEnded
            ? (scienceBosses.Phase == ScienceBossPhase.Oppenheimer ? SurvivalPhase.MiniBoss : SurvivalPhase.Boss)
            : clock == null ? SurvivalPhase.Waves : clock.Phase;
        public bool IsRunning => initialized && Phase != SurvivalPhase.Victory && Phase != SurvivalPhase.Defeat;
        public double Elapsed => clock == null ? 0d : clock.Elapsed;
        public double MiniBossAt => clock == null ? miniBossAtSeconds : clock.MiniBossAt;
        internal bool UsesTimedExam => twentyMinuteExam;
        public bool IsTimedMainExam => timedMainExam;
        public double NextExamBossAt => nextExamCheckpoint <= SurvivalWaveRules.ExamBossCount
            ? nextExamCheckpoint * SurvivalWaveRules.ExamCheckpointSeconds : SurvivalWaveRules.ExamDuration;
        public KnowledgeChallenge NextExamBoss => (KnowledgeChallenge)Mathf.Clamp(nextExamCheckpoint, 1, SurvivalWaveRules.ExamBossCount);
        public int Rotation => SurvivalWaveRules.Rotation(Elapsed);
        public int ActiveCount => active.Count;
        internal IReadOnlyList<SurvivalMob> ActiveMobs => active;
        public int CreatedCount => created;
        public int Kills { get; private set; }
        public bool IsSequential => spawnMode == SurvivalSpawnMode.Sequential;
        public int MobTypeCount => mobSprites == null ? 0 : mobSprites.Length;
        public int NextMobRank => sequence == null ? 1 : sequence.NextRank;
        public PlayerHealth Player => player;
        public EnemyHealth CurrentBoss => soloBoss != null ? (IsRunning ? soloBoss : null)
            : timedMainExam || IsDungeon ? null
            : scienceBosses != null && scienceBosses.HasStarted ? scienceBosses.CurrentEnemy
            : Phase == SurvivalPhase.MiniBoss || Phase == SurvivalPhase.Boss ? bossEncounter.CurrentEnemy : null;
        public ScienceBossSequence ScienceBosses => scienceBosses;
        public string CurrentBossName => soloBoss != null ? KnowledgeChallengeProgression.Title(soloChallenge).Split('·')[0].Trim()
            : scienceBosses != null && scienceBosses.HasStarted ? scienceBosses.CurrentName
            : Phase == SurvivalPhase.MiniBoss ? "다비드" : "미켈란젤로";
        public string CurrentSkill => soloBoss != null ? SoloSkill()
            : scienceBosses != null && scienceBosses.HasStarted ? scienceBosses.CurrentSkill : "";
        public string VictoryDescription => challenges != null && challenges.IsPractice ? "보스 연습을 마쳤어요"
            : timedMainExam ? "최종 보스 아인슈타인을 쓰러뜨렸어요"
            : scienceBosses != null ? "모든 보스를 쓰러뜨렸어요" : "다비드와 미켈란젤로를 쓰러뜨렸어요";

        public event Action<Vector3> MobDefeated;
        public event Action<Vector3, int> ExperienceDropped;
        private int nextElite;
        private bool soloExperienceDropped;
        public int EliteSpawnCount { get; private set; }
        private int LiveMobLimit => timedMainExam ? Mathf.Max(maximumMobs, SurvivalWaveRules.ExamMobLimit(Elapsed)) : maximumMobs;
        internal event Action RunStarting;
        public event Action RunRestarted;
        public event Action RunEnded;

        private void Start()
        {
            if (player == null || weapon == null || arenaCamera == null || mobPrefab == null
                || miniBoss == null || mainBoss == null || bossEncounter == null || mobSprites == null
                || (twentyMinuteExam && (scienceBosses == null || scienceBosses.OppenheimerEnemy == null || scienceBosses.EinsteinEnemy == null))
                || (twentyMinuteExam && MobTypeCount != 15)
                || (IsSequential ? MobTypeCount < 1 || MobTypeCount > 15 : MobTypeCount != 10))
            {
                Debug.LogError("StudentRaiser: 학생·보스 및 잡몹 참조를 확인하세요. 본시험은 15종, 순차 소환은 1~15종, 기존 혼합 웨이브는 10종입니다.", this);
                enabled = false;
                return;
            }
            foreach (var sprite in mobSprites)
                if (sprite == null) { Debug.LogError("설정한 잡몹 이미지를 빠짐없이 연결하세요.", this); enabled = false; return; }
            RestartRun();
        }

        private void Update()
        {
            if (!IsRunning && initialized && Input.GetKeyDown(KeyCode.R)) RestartRun();
            if (Time.deltaTime > 0f) Advance(Time.deltaTime);
        }

        private void LateUpdate()
        {
            if (Time.deltaTime > 0f) SynchronizeBossPhase(Time.deltaTime);
        }

        public void RestartRun() => RestartRun(default);

        private void RestartRun(DungeonRun dungeon)
        {
            if (!initialized)
            {
                playerStart = player.transform.position;
                initialized = true;
            }
            StopSoloBoss();
            challenges = GetComponent<KnowledgeChallengeProgression>();
            if (challenges != null && challenges.isActiveAndEnabled) challenges.BeginRunSelection();
            bossEncounter.enabled = false;
            if (scienceBosses != null) scienceBosses.ResetSequence();
            weapon.enabled = false;
            miniBoss.gameObject.SetActive(false);
            mainBoss.gameObject.SetActive(false);
            if (slamEffect != null) slamEffect.Clear();
            ClearMobs();
            Dungeon = dungeon;
            var practice = !IsDungeon && challenges != null && challenges.isActiveAndEnabled && challenges.IsPractice;
            timedMainExam = twentyMinuteExam && !practice && !IsDungeon;
            examPackPhase = 0;
            examPackIndex = 0;
            nextExamCheckpoint = 1;
            nextElite = EliteSpawnCount = 0;
            clock = new SurvivalWaveClock(practice || IsDungeon ? .1d : timedMainExam ? SurvivalWaveRules.ExamDuration : miniBossAtSeconds);
            random = new System.Random(randomSeed);
            sequence = new SurvivalMobSequence(MobTypeCount);
            Kills = 0;
            spawnRemaining = 0f;
            contactCooldown = 0f;
            player.transform.position = playerStart;
            DamageReport.Begin();
            RunStarting?.Invoke();
            examStage = GetComponent<KnowledgeDifficultyProgression>()?.ActiveStage ?? 1;
            player.ResetHealth();
            weapon.SetTarget(miniBoss);
            weapon.RestartEncounter();
            weapon.enabled = true;
            if (IsDungeon) BeginDungeon();
            else if (practice) BeginPractice(challenges.ActiveChallenge);
            else if (timedMainExam) SpawnExamPack(SurvivalWaveRules.OpeningPack, 0, false);
            else for (var i = 0; i < 4; i++) SpawnOne();
            RunRestarted?.Invoke();
        }

        public void Advance(float deltaTime)
        {
            if (!IsRunning) return;
            var dt = Mathf.Max(0f, deltaTime);
            contactCooldown = Mathf.Max(0f, contactCooldown - dt);
            if (IsDungeon) { AdvanceDungeon(dt); return; }
            if (!player.IsAlive) { Finish(false); return; }
            if (!timedMainExam && soloBoss != null)
            {
                clock.Advance(dt);
                if (!soloBoss.IsAlive) Finish(true);
                return;
            }
            var reachedBossTime = clock.Advance(dt);
            if (timedMainExam) SynchronizeExamBoss();
            else if (reachedBossTime && Phase == SurvivalPhase.Waves) BeginBossSequence();
            if (!IsRunning) return;
            for (var i = active.Count - 1; i >= 0; i--)
            {
                var mob = active[i];
                if (!mob.Health.IsAlive) Recycle(mob, true);
                else if (Vector2.Distance(mob.transform.position, player.transform.position)
                    > Mathf.Max(arenaCamera.orthographicSize, arenaCamera.orthographicSize * arenaCamera.aspect) + 12f)
                {
                    if (mob.IsElite) { mob.CancelSpecialAttack(); mob.transform.position = SpawnPosition(); }
                    else Recycle(mob, false);
                }
            }
            if (timedMainExam)
            {
                var phase = SurvivalWaveRules.ExamPackPhase(Elapsed);
                if (phase != examPackPhase)
                {
                    examPackPhase = phase;
                    examPackIndex = 0;
                }
                SpawnScheduledElites();
            }
            var interval = timedMainExam ? SurvivalWaveRules.ExamSpawnInterval(examPackPhase)
                : IsSequential ? Mathf.Max(0.1f, sequentialSpawnInterval)
                : SurvivalWaveRules.SpawnInterval(Rotation, Phase != SurvivalPhase.Waves);
            runBuildProgression ??= GetComponent<SurvivalRunProgression>();
            if(timedMainExam && runBuildProgression!=null)interval*=runBuildProgression.SpawnIntervalScale;
            // Lost frames never create an unbounded backlog of spawns in a single update.
            spawnRemaining += Mathf.Min(dt, 0.25f);
            if (spawnRemaining >= interval)
            {
                spawnRemaining = timedMainExam ? spawnRemaining - interval : 0f;
                if (timedMainExam)
                {
                    if (active.Count >= LiveMobLimit) return;
                    var index = examPackIndex++;
                    var split = Elapsed >= SurvivalWaveRules.ExamCheckpointSeconds && index % 3 != 0;
                    SpawnExamPack(SurvivalWaveRules.ExamPack(examPackPhase, index), (index + examPackPhase + 1) % 4, split);
                }
                else SpawnOne();
            }
        }

        public void SynchronizeBossPhase(float deltaTime = 0f)
        {
            if (!IsRunning || IsDungeon) return;
            if (!player.IsAlive) { Finish(false); return; }
            if (timedMainExam) { SynchronizeExamBoss(); return; }
            if (soloBoss != null)
            {
                if (!soloBoss.IsAlive) Finish(true);
                return;
            }
            if (Phase == SurvivalPhase.Waves) return;
            if (scienceBosses != null && scienceBosses.HasStarted)
            {
                scienceBosses.Advance();
                if (scienceBosses.HasEnded) Finish(scienceBosses.Phase == ScienceBossPhase.Victory);
                return;
            }
            bossEncounter.Advance(deltaTime);
            // The scene's entrance delay is zero: promote the boss during the same frame as the mini-boss death.
            if (bossEncounter.Phase == DavidMichelangeloPhase.Transition) bossEncounter.Advance(0f);
            if (bossEncounter.Phase == DavidMichelangeloPhase.Michelangelo) clock.MiniBossDefeated();
            if (bossEncounter.HasEnded)
            {
                if (bossEncounter.Phase == DavidMichelangeloPhase.Victory && scienceBosses != null)
                {
                    miniBoss.gameObject.SetActive(false);
                    mainBoss.gameObject.SetActive(false);
                    scienceBosses.BeginSequence();
                }
                else Finish(bossEncounter.Phase == DavidMichelangeloPhase.Victory);
            }
        }

        public void PreviewMiniBossNow()
        {
            if (!IsRunning || IsDungeon || Phase != SurvivalPhase.Waves) return;
            if (timedMainExam) return; // The stage timer advances only during the actual exam.
            clock.Advance(Mathf.Max(0f, miniBossAtSeconds - (float)clock.Elapsed) + 0.001f);
            BeginBossSequence();
        }

        private void BeginBossSequence()
        {
            if (Phase != SurvivalPhase.Waves || !player.IsAlive) return;
            if (!clock.BeginMiniBoss()) return;
            var position = player.transform.position;
            var remainingHealth = player.ExactCurrentHealth;
            var body = player.GetComponent<SpriteRenderer>();
            var previousColor = body.color;
            // This director owns the sequence tick and retry key in the survival scene.
            bossEncounter.enabled = false;
            bossEncounter.RestartEncounter();
            player.transform.position = position;
            player.PreserveHealthAfterRestart(remainingHealth);
            body.color = previousColor;
            miniBoss.transform.position = position + new Vector3(1.5f, 4.1f, 0f);
        }

        private void Finish(bool victory)
        {
            if (!clock.Finish(victory, IsDungeon)) return;
            CompleteDamageReport();
            StopSoloBoss();
            if (scienceBosses != null) scienceBosses.StopSequence(victory);
            weapon.enabled = false;
            bossEncounter.enabled = false;
            miniBoss.gameObject.SetActive(false);
            mainBoss.gameObject.SetActive(false);
            if (slamEffect != null) slamEffect.Clear();
            ClearMobs();
            RunEnded?.Invoke();
        }

        internal EnemyHealth PracticeEnemy(KnowledgeChallenge challenge) => challenge switch
        {
            KnowledgeChallenge.David => miniBoss,
            KnowledgeChallenge.Michelangelo => mainBoss,
            KnowledgeChallenge.Oppenheimer => scienceBosses != null ? scienceBosses.OppenheimerEnemy : null,
            KnowledgeChallenge.Einstein => scienceBosses != null ? scienceBosses.EinsteinEnemy : null,
            _ => null
        };

        private void BeginPractice(KnowledgeChallenge challenge)
        {
            clock.Advance(clock.MiniBossAt);
            clock.BeginMiniBoss();
            clock.MiniBossDefeated();
            BeginSoloBoss(challenge);
        }

        private void SynchronizeExamBoss()
        {
            if (soloBoss != null && !soloBoss.IsAlive)
            {
                if (!soloExperienceDropped)
                {
                    soloExperienceDropped = true;
                    ExperienceDropped?.Invoke(soloBoss.transform.position, 5);
                }
                if (clock.Phase == SurvivalPhase.Boss) { Finish(true); return; }
                StopSoloBoss();
            }

            var checkpoint = SurvivalWaveRules.ExamCheckpoint(Elapsed);
            if (checkpoint < nextExamCheckpoint) return;
            nextExamCheckpoint = checkpoint + 1;
            StopSoloBoss();
            if (checkpoint == SurvivalWaveRules.ExamBossCount)
            {
                clock.BeginMiniBoss();
                clock.MiniBossDefeated();
            }
            BeginSoloBoss((KnowledgeChallenge)checkpoint);
        }

        private void BeginSoloBoss(KnowledgeChallenge challenge)
        {
            soloExperienceDropped = false;
            soloBoss = PracticeEnemy(challenge);
            soloChallenge = challenge;
            if (soloBoss == null) { Debug.LogError("시험 보스 참조가 없습니다.", this); Finish(false); return; }
            soloBoss.transform.position = player.transform.position
                + new Vector3(challenge == KnowledgeChallenge.David ? 1.5f : 0f, 4.1f, 0f);
            soloBoss.transform.position = SchoolStageMap.PlaceActor(soloBoss, soloBoss.transform.position, .55f);
            soloBoss.gameObject.SetActive(true);
            soloBoss.ResetHealth();
            var chase = soloBoss.GetComponent<BossChase>();
            chase.SetTarget(player.transform);
            chase.SetTargetOffset(Vector2.zero);
            chase.enabled = true;
            chase.PausePursuit(false);
            if (soloBoss.TryGetComponent(out BossSlamAttack slam))
            {
                slam.enabled = challenge == KnowledgeChallenge.David;
                if (slam.enabled) { slam.Bind(player, slamEffect); slam.ResetAttack(); }
            }
            if (soloBoss.TryGetComponent(out MarbleEruptionAttack marble)) { marble.enabled = true; marble.ResetAttack(); }
            if (soloBoss.TryGetComponent(out OppenheimerCriticalChainAttack critical)) { critical.enabled = true; critical.ResetAttack(); }
            if (soloBoss.TryGetComponent(out EinsteinTimeAttack time)) { time.enabled = true; time.ResetAttack(); }
            weapon.SetTarget(soloBoss);
            if (!timedMainExam) weapon.RestartEncounter();
        }

        private string SoloSkill()
        {
            if (soloBoss.TryGetComponent(out OppenheimerCriticalChainAttack critical)) return critical.SkillName;
            if (soloBoss.TryGetComponent(out EinsteinTimeAttack time)) return time.SkillName;
            return soloChallenge == KnowledgeChallenge.David ? "철구 내려찍기" : "석재 분출";
        }

        private void StopSoloBoss()
        {
            if (soloBoss == null) return;
            soloBoss.RecordScoreDamage = null;
            if (soloBoss.TryGetComponent(out BossSlamAttack slam)) { slam.ResetAttack(); slam.enabled = false; }
            if (soloBoss.TryGetComponent(out MarbleEruptionAttack marble)) { marble.CancelAttack(); marble.enabled = false; }
            if (soloBoss.TryGetComponent(out OppenheimerCriticalChainAttack critical)) { critical.CancelAttack(); critical.enabled = false; }
            if (soloBoss.TryGetComponent(out EinsteinTimeAttack time)) { time.CancelAttack(); time.enabled = false; }
            if (soloBoss.TryGetComponent(out BossChase chase)) { chase.PausePursuit(true); chase.enabled = false; }
            soloBoss.gameObject.SetActive(false);
            soloBoss = null;
        }

        private void SpawnOne() => SpawnMob(0, null);

        private SurvivalMob SpawnMob(int examRank, Vector3? position, SurvivalMobProfile? dungeonProfile = null,
            bool shield = false, bool attackAnswerBox = false, bool elite = false, int eliteHealth = 0)
        {
            var limit = LiveMobLimit + (elite ? SurvivalWaveRules.EliteMinutes.Length : 0);
            if (active.Count >= limit) return null;
            SurvivalMob mob = null;
            while (pool.Count > 0 && mob == null) mob = pool.Dequeue();
            if (mob == null)
            {
                if (created >= limit) return null;
                mob = Instantiate(mobPrefab);
                SceneManager.MoveGameObjectToScene(mob.gameObject, gameObject.scene);
                mob.transform.SetParent(transform, false);
                created++;
            }
            // Only consume a rank after a pooled/new slot is available; a full arena cannot skip ranks.
            var rank = examRank > 0 ? examRank : IsSequential
                ? sequence.TakeNext() : SurvivalWaveRules.PickRank(Rotation, random.Next(100));
            mob.ActiveIndex = active.Count;
            active.Add(mob);
            var healthScale = timedMainExam ? SurvivalWaveRules.ExamMobHealth(Elapsed, examStage) : 1f;
            var damageScale = timedMainExam ? SurvivalWaveRules.ExamMobDamage(Elapsed, examStage) : 1f;
            var profile = dungeonProfile ?? (examRank > 0 ? SurvivalWaveRules.ExamProfile(rank, examPackPhase) : (SurvivalMobProfile?)null);
            if (elite)
            {
                var original = profile.Value;
                profile = new SurvivalMobProfile(original.Role, Mathf.Max(1, eliteHealth), original.Damage,
                    original.Speed * .92f, original.Size * 1.25f);
                healthScale = 1f; // The reference boss HP already includes this page's multiplier.
            }
            mob.Spawn(this, player, mobSprites[rank - 1], rank,
                SchoolStageMap.SpawnPoint(this, position ?? SpawnPosition(), player.transform.position),
                healthScale, damageScale, profile, shield, attackAnswerBox, elite);
            return mob;
        }

        private void SpawnScheduledElites()
        {
            while (nextElite < SurvivalWaveRules.EliteMinutes.Length && Elapsed >= SurvivalWaveRules.EliteMinutes[nextElite] * 60d)
            {
                var minute = SurvivalWaveRules.EliteMinutes[nextElite];
                var reference = minute < 10 ? miniBoss : scienceBosses.OppenheimerEnemy;
                var mob = SpawnMob(13 + nextElite % 3, SpawnPosition(), elite: true,
                    eliteHealth: Mathf.Max(1, Mathf.CeilToInt(reference.MaxHealth * .5f)));
                if (mob == null) return;
                nextElite++;
                EliteSpawnCount++;
            }
        }

        private void SpawnExamPack(int[] ranks, int edge, bool split)
        {
            var front = split ? (ranks.Length + 1) / 2 : ranks.Length;
            var anchor = (float)random.NextDouble() * 2f - 1f;
            for (var i = 0; i < ranks.Length && active.Count < LiveMobLimit; i++)
            {
                var otherEdge = i >= front;
                var count = otherEdge ? ranks.Length - front : front;
                var slot = otherEdge ? i - front : i;
                var position = ExamEntry(otherEdge ? (edge + 1) % 4 : edge, slot, count, anchor);
                SpawnMob(ranks[i], position);
            }
        }

        private Vector3 ExamEntry(int edge, int slot, int count, float anchor)
        {
            var center = arenaCamera.transform.position;
            var halfHeight = arenaCamera.orthographicSize;
            var halfWidth = halfHeight * arenaCamera.aspect;
            var horizontal = edge % 2 == 0;
            var halfSpan = horizontal ? halfWidth : halfHeight;
            var spacing = Mathf.Min(1.25f, halfSpan / Mathf.Max(1, count - 1));
            var tangent = anchor * halfSpan * .35f + (slot - (count - 1) * .5f) * spacing;
            var setback = 1f + (slot % 2) * .32f;
            var distance = (horizontal ? halfHeight : halfWidth) + setback;
            var sign = edge < 2 ? 1 : -1;
            return horizontal ? new Vector3(center.x + tangent, center.y + sign * distance, 0)
                : new Vector3(center.x + sign * distance, center.y + tangent, 0);
        }

        internal bool HasRoomForMobWarning()
        {
            var warnings = 0;
            foreach (var mob in active)
                if (mob.HasMobWarning && ++warnings >= 3) return false;
            return true;
        }

        private Vector3 SpawnPosition()
        {
            var center = arenaCamera.transform.position;
            var halfHeight = arenaCamera.orthographicSize + 1.1f;
            var halfWidth = arenaCamera.orthographicSize * arenaCamera.aspect + 1.1f;
            var perimeter = (float)random.NextDouble() * (halfWidth + halfHeight) * 4f;
            if (perimeter < halfWidth * 2f) return new Vector3(center.x - halfWidth + perimeter, center.y + halfHeight, 0f);
            perimeter -= halfWidth * 2f;
            if (perimeter < halfHeight * 2f) return new Vector3(center.x + halfWidth, center.y + halfHeight - perimeter, 0f);
            perimeter -= halfHeight * 2f;
            if (perimeter < halfWidth * 2f) return new Vector3(center.x + halfWidth - perimeter, center.y - halfHeight, 0f);
            perimeter -= halfWidth * 2f;
            return new Vector3(center.x - halfWidth, center.y - halfHeight + perimeter, 0f);
        }

        public void Recycle(SurvivalMob mob, bool defeated)
        {
            if (mob == null || !mob.IsSpawned) return;
            var defeatPosition = mob.transform.position;
            var experienceValue = mob.IsElite ? 5 : 1;
            var index = mob.ActiveIndex;
            var last = active[active.Count - 1];
            active[index] = last;
            last.ActiveIndex = index;
            active.RemoveAt(active.Count - 1);
            mob.ReturnToPool();
            pool.Enqueue(mob);
            if (mob == dungeonManager)
            {
                DungeonManagerDefeated = defeated;
                dungeonManager = null;
                return;
            }
            if (defeated)
            {
                Kills++;
                MobDefeated?.Invoke(defeatPosition);
                ExperienceDropped?.Invoke(defeatPosition, experienceValue);
            }
        }

        private void ClearMobs()
        {
            while (active.Count > 0) Recycle(active[active.Count - 1], false);
        }

        public Vector2 Separation(SurvivalMob current)
        {
            var result = Vector2.zero;
            var nearby = 0;
            foreach (var other in active)
            {
                if (other == current || !other.Health.IsAlive) continue;
                var delta = (Vector2)(current.transform.position - other.transform.position);
                var minimum = current.Radius + other.Radius;
                var squared = delta.sqrMagnitude;
                if (squared > 0.0001f && squared < minimum * minimum)
                {
                    result += delta / Mathf.Max(0.05f, squared);
                    if (++nearby >= 8) break;
                }
            }
            return Vector2.ClampMagnitude(result, 1f);
        }

        public void TryContactDamage(int damage)
        {
            if (!IsRunning || !player.IsAlive || contactCooldown > 0f) return;
            player.ApplyDamage(damage);
            contactCooldown = 0.7f;
        }

        public void CollectTargets(Vector3 origin, float range, int maximum, List<EnemyHealth> results)
        {
            results.Clear();
            if (!IsRunning || maximum <= 0) return;
            var boss = CurrentBoss;
            if (CanTarget(boss, origin, range)) results.Add(boss);
            while (results.Count < maximum)
            {
                EnemyHealth nearest = null;
                var distance = range * range;
                foreach (var mob in active)
                {
                    var enemy = mob.Health;
                    if (results.Contains(enemy) || !CanTarget(enemy, origin, range)) continue;
                    var squared = (enemy.AimPoint - origin).sqrMagnitude;
                    if (squared <= distance) { distance = squared; nearest = enemy; }
                }
                if (nearest == null) break;
                results.Add(nearest);
            }
        }

        private bool CanTarget(EnemyHealth enemy, Vector3 origin, float range)
        {
            if (enemy == null || !enemy.isActiveAndEnabled || !enemy.IsAlive
                || (enemy.AimPoint - origin).sqrMagnitude > range * range) return false;
            var point = arenaCamera.WorldToViewportPoint(enemy.AimPoint);
            return point.z > 0f && point.x >= 0f && point.x <= 1f && point.y >= 0f && point.y <= 1f;
        }

    }
}
