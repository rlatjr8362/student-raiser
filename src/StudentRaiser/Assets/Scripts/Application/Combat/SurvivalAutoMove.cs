using System.Collections.Generic;
using UnityEngine;

namespace StudentRaiser
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SurvivalWaveDirector), typeof(SurvivalRunProgression))]
    public sealed class SurvivalAutoMove : MonoBehaviour
    {
        private const int AutoRestartDelay = 5;
        private const float PlanInterval = 0.08f;
        private const float LookAhead = 0.72f;
        private const int PathSamples = 4;
        private const float LootProximityWeight = .65f;
        private static readonly Vector2[] Headings = BuildHeadings();

        private readonly List<Vector2> fragments = new List<Vector2>();
        private readonly List<AutoMoveHazard> hazards = new List<AutoMoveHazard>();
        private readonly List<MobThreat> mobs = new List<MobThreat>();
        private readonly List<IAutoMoveHazardSource> bossSources = new List<IAutoMoveHazardSource>();
        private SurvivalWaveDirector director;
        private SurvivalRunProgression progression;
        private SurvivalPermanentProgression permanent;
        private PlayerMovementInput playerInput;
        private PlayerMovement movement;
        private EnemyHealth cachedBoss;
        private EnemyHealth combatTarget;
        private KnowledgeCombatBuild combatBuild;
        private float nextPlanAt;
        private Vector2 plannedDirection;
        private double? restartAt;

        public bool AutoHuntEnabled { get; private set; }
        public int AutoRestartSecondsRemaining => restartAt.HasValue
            ? Mathf.Max(0, Mathf.CeilToInt((float)(restartAt.Value - Time.unscaledTimeAsDouble)))
            : AutoRestartDelay;

        private void OnEnable()
        {
            director = GetComponent<SurvivalWaveDirector>();
            progression = GetComponent<SurvivalRunProgression>();
            permanent = GetComponent<SurvivalPermanentProgression>();
            if (director.Player == null
                || !director.Player.TryGetComponent(out playerInput)
                || !director.Player.TryGetComponent(out movement))
            {
                Debug.LogError("AUTO 사냥에 학생의 이동과 입력 컴포넌트가 필요합니다.", this);
                enabled = false;
                return;
            }
            playerInput.ResolveMoveInput = ResolveDirection;
            director.RunRestarted += OnRunRestarted;
        }

        private void OnDisable()
        {
            if (playerInput != null && playerInput.ResolveMoveInput == ResolveDirection)
                playerInput.ResolveMoveInput = null;
            if (director != null) director.RunRestarted -= OnRunRestarted;
            SetAutoHunt(false);
        }

        private void Update()
        {
            if (!AutoHuntEnabled || permanent == null || !permanent.isActiveAndEnabled
                || !permanent.HasResult || director.IsRunning || director.IsDungeon || progression.ManagementOpen
                || progression.EditingPriority || progression.CurrentOffer.Count > 0)
            {
                restartAt = null;
                return;
            }

            var now = Time.unscaledTimeAsDouble;
            restartAt ??= now + AutoRestartDelay;
            if (now >= restartAt.Value)
            {
                permanent.EnhanceBeforeAutomaticRestart();
                director.RestartRun();
            }
        }

        public void SetAutoHunt(bool active)
        {
            if (active == AutoHuntEnabled || (active && !isActiveAndEnabled)) return;
            AutoHuntEnabled = active;
            restartAt = null;
            ClearPlan();
        }

        private void OnRunRestarted()
        {
            restartAt = null;
            ClearPlan();
        }

        private void ClearPlan()
        {
            nextPlanAt = 0f;
            plannedDirection = Vector2.zero;
        }

        private Vector2 ResolveDirection(Vector2 manualDirection)
        {
            if (!AutoHuntEnabled || manualDirection.sqrMagnitude > 0f || !progression.RunActive
                || Time.deltaTime <= 0f || progression.PendingChoices > 0 || progression.EditingPriority
                || progression.ManagementOpen)
            {
                ClearPlan();
                return manualDirection;
            }
            if (Time.time < nextPlanAt) return plannedDirection;
            plannedDirection = PlanDirection();
            nextPlanAt = Time.time + PlanInterval;
            return plannedDirection;
        }

        private Vector2 PlanDirection()
        {
            var origin = (Vector2)movement.transform.position;
            ReadThreats(origin);
            progression.CollectFragmentPositions(fragments);
            var goal = FindGoal(origin, out var passThroughFragment);
            if (goal.HasValue)
            {
                var routed = SchoolStageMap.RouteGoal(this, origin, goal.Value);
                if ((routed - goal.Value).sqrMagnitude > .01f) passThroughFragment = false;
                goal = routed;
            }
            var bestDirection = Vector2.zero;
            var bestScore = Score(bestDirection, origin, goal, passThroughFragment);
            if (goal.HasValue)
            {
                var offset = goal.Value - origin;
                var direct = passThroughFragment ? offset.normalized
                    : Vector2.ClampMagnitude(offset / (movement.MoveSpeed * LookAhead), 1f);
                Consider(direct, origin, goal, passThroughFragment, ref bestDirection, ref bestScore);
            }
            foreach (var heading in Headings)
                Consider(heading, origin, goal, passThroughFragment, ref bestDirection, ref bestScore);
            return bestDirection;
        }

        private void ReadThreats(Vector2 origin)
        {
            combatBuild = GetComponent<KnowledgeCombatBuild>();
            combatTarget = null;
            if (combatBuild != null && combatBuild.isActiveAndEnabled)
            {
                var bossTarget = director.CurrentBoss;
                if (bossTarget != null && bossTarget.IsAlive) combatTarget = bossTarget;
                else
                {
                    var closest = float.PositiveInfinity;
                    foreach (var candidate in director.ActiveMobs)
                    {
                        if (!candidate.Health.IsAlive) continue;
                        var distance = ((Vector2)candidate.Health.AimPoint - origin).sqrMagnitude;
                        if (distance >= closest) continue;
                        closest = distance;
                        combatTarget = candidate.Health;
                    }
                }
            }
            mobs.Clear();
            hazards.Clear();
            var playerRadius = director.Player.HitRadius;
            foreach (var mob in director.ActiveMobs)
            {
                if (!mob.Health.IsAlive) continue;
                var position = (Vector2)mob.transform.position;
                var contactRadius = mob.Radius + playerRadius + 0.18f;
                if ((position - origin).sqrMagnitude > 12f * 12f) continue;
                mobs.Add(new MobThreat(position, origin, contactRadius, mob.isActiveAndEnabled ? mob.MoveSpeed : 0f));
                mob.CollectAttackHazard(hazards);
            }

            var boss = director.CurrentBoss;
            if (boss != cachedBoss)
            {
                cachedBoss = boss;
                bossSources.Clear();
                if (boss != null) boss.GetComponents(bossSources);
            }
            if (boss != null && boss.IsAlive)
                foreach (var source in bossSources) source.CollectHazards(hazards, LookAhead + PlanInterval);
        }

        private Vector2? FindGoal(Vector2 origin, out bool passThroughFragment)
        {
            if (director.Dungeon.Kind == DungeonKind.Defense)
            {
                passThroughFragment = false;
                var awayFromBox = origin - director.AnswerBoxPosition;
                if (awayFromBox.sqrMagnitude < .01f) awayFromBox = Vector2.down;
                return director.AnswerBoxPosition + awayFromBox.normalized * .95f;
            }
            var collectOnPass = director.UsesTimedExam;
            var pickupRadius = progression.PickupRadius;
            var bestCost = float.PositiveInfinity;
            Vector2? goal = null;
            foreach (var fragment in fragments)
            {
                var distance = Vector2.Distance(origin, fragment);
                // This frame's pickup check will collect fragments already within reach.
                if (collectOnPass && distance <= pickupRadius) continue;
                if (distance >= bestCost) continue;
                var approach = fragment;
                var arrival = LookAhead;
                if (collectOnPass)
                {
                    // Aim for the near edge of the pickup radius, even if the fragment itself is under an enemy.
                    approach -= (fragment - origin) * (pickupRadius / distance);
                    arrival = Mathf.Min(LookAhead, (distance - pickupRadius) / movement.MoveSpeed);
                }
                var cost = distance + CrowdPressure(approach, arrival, collectOnPass ? LootProximityWeight : 1.8f)
                    + AttackPressure(approach);
                if (cost >= bestCost) continue;
                bestCost = cost;
                goal = fragment;
            }
            passThroughFragment = collectOnPass && goal.HasValue;
            if (goal.HasValue) return goal;
            var exploration = SchoolStageMap.ExplorationGoal(this, origin);
            if (exploration.HasValue || combatTarget == null) return exploration;
            // Stay at the current build's useful range when no knowledge fragments need collecting.
            var targetPoint = (Vector2)combatTarget.AimPoint;
            var away = origin - targetPoint;
            if (away.sqrMagnitude < .01f) away = Vector2.down;
            return targetPoint + away.normalized * combatBuild.DesiredCombatRange;
        }

        private void Consider(Vector2 direction, Vector2 origin, Vector2? goal, bool passThroughFragment,
            ref Vector2 bestDirection, ref float bestScore)
        {
            var score = Score(direction, origin, goal, passThroughFragment);
            if (score <= bestScore) return;
            bestDirection = direction;
            bestScore = score;
        }

        private float Score(Vector2 direction, Vector2 origin, Vector2? goal, bool passThroughFragment)
        {
            var startDistance = goal.HasValue ? Vector2.Distance(origin, goal.Value) : 0f;
            var closestDistance = startDistance;
            var end = origin;
            var danger = 0f;
            var worstAttack = 0f;
            var proximityWeight = passThroughFragment ? LootProximityWeight : 1.8f;
            for (var index = 1; index <= PathSamples; index++)
            {
                var time = LookAhead * index / PathSamples;
                end = movement.PredictPosition(direction, time);
                var attack = AttackPressure(end);
                var risk = CrowdPressure(end, time, proximityWeight) + attack;
                worstAttack = Mathf.Max(worstAttack, attack);
                danger += risk * (index == PathSamples ? 1.5f : 1f) / PathSamples;
                if (goal.HasValue && !passThroughFragment)
                    closestDistance = Mathf.Min(closestDistance, Vector2.Distance(end, goal.Value));
            }

            var score = -danger + Vector2.Dot(direction, plannedDirection) * 0.12f - direction.magnitude * 0.18f;
            if (director.Dungeon.Kind == DungeonKind.Defense)
                score -= Mathf.Max(0f, Vector2.Distance(end, director.AnswerBoxPosition) - 1.8f) * 5f;
            else if (!passThroughFragment && combatTarget != null && combatTarget.IsAlive)
            {
                var point = (Vector2)combatTarget.AimPoint;
                var wanted = combatBuild.DesiredCombatRange;
                var startError = Mathf.Abs(Vector2.Distance(origin, point) - wanted);
                var endError = Mathf.Abs(Vector2.Distance(end, point) - wanted);
                // Attack positioning is a soft preference; crowd and boss hazards retain the larger penalties.
                score += (startError - endError) * .55f;
            }
            if (!goal.HasValue) return score;
            if (passThroughFragment)
            {
                // Collect along the path. Passing beyond the fragment is as valid as ending beside it.
                var travel = end - origin;
                var offset = goal.Value - origin;
                var fraction = Mathf.Clamp01(Vector2.Dot(offset, travel) / Mathf.Max(.0001f, travel.sqrMagnitude));
                var distanceToPath = (offset - travel * fraction).magnitude;
                score += (startDistance - distanceToPath) * 2f - worstAttack * .4f;
                if (distanceToPath <= progression.PickupRadius) score += 4f;
                return score;
            }
            score += (startDistance - Vector2.Distance(end, goal.Value)) * 0.65f;
            score += (startDistance - closestDistance) * 0.45f;
            if (closestDistance <= progression.PickupRadius) score += 1.5f;
            return score;
        }

        private float CrowdPressure(Vector2 point, float time, float proximityWeight)
        {
            var pressure = 0f;
            foreach (var mob in mobs)
            {
                var distance = Vector2.Distance(point, mob.PositionAt(time));
                var clearance = distance - mob.ContactRadius;
                var near = Mathf.Clamp01(1f - clearance / 1.55f);
                pressure += near * near * proximityWeight + Mathf.Max(0f, -clearance) * 24f;
            }
            return pressure;
        }

        private float AttackPressure(Vector2 point)
        {
            var pressure = 0f;
            var padding = director.Player.HitRadius + 0.20f;
            foreach (var hazard in hazards)
            {
                var clearance = hazard.DistanceTo(point) - hazard.Radius - padding;
                var near = Mathf.Clamp01(1f - clearance / 0.50f);
                pressure += near * near * 9f + Mathf.Max(0f, -clearance) * 38f;
            }
            return pressure;
        }

        private static Vector2[] BuildHeadings()
        {
            var headings = new Vector2[16];
            for (var index = 0; index < headings.Length; index++)
            {
                var angle = index * Mathf.PI * 2f / headings.Length;
                headings[index] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }
            return headings;
        }

        private readonly struct MobThreat
        {
            private readonly Vector2 position;
            private readonly Vector2 chaseDirection;
            private readonly float speed;
            private readonly float travelLimit;
            public float ContactRadius { get; }

            public MobThreat(Vector2 position, Vector2 player, float contactRadius, float speed)
            {
                this.position = position;
                this.speed = speed;
                ContactRadius = contactRadius;
                var offset = player - position;
                chaseDirection = offset.normalized;
                travelLimit = Mathf.Max(0f, offset.magnitude - contactRadius);
            }

            public Vector2 PositionAt(float time) => position + chaseDirection * Mathf.Min(travelLimit, speed * time);
        }
    }
}
