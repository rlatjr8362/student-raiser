using System;
using UnityEngine;

namespace StudentRaiser
{
    public enum SchoolDiscoveryKind { Fountain, Knowledge, Magnet }

    public sealed class SchoolDiscovery
    {
        public Vector2 Position { get; }
        public SchoolDiscoveryKind Kind { get; }
        public bool Claimed { get; internal set; }
        public string Name => Kind == SchoolDiscoveryKind.Fountain ? "학교 급수대" : Kind == SchoolDiscoveryKind.Knowledge ? "학습 꾸러미" : "분실물 꾸러미";
        public SchoolDiscovery(Vector2 position, SchoolDiscoveryKind kind) { Position = position; Kind = kind; }
    }

    [DefaultExecutionOrder(280)]
    public sealed class SchoolStageMap : MonoBehaviour
    {
        public static SchoolStageMap Current { get; private set; }
        public SchoolStageLayout Layout { get; private set; }
        public SchoolStageGeometry Geometry { get; private set; } = new SchoolStageGeometry(SchoolStageLayout.Schoolyard);
        public SchoolDiscovery[] Discoveries { get; private set; } = Array.Empty<SchoolDiscovery>();
        public bool Active => isActiveAndEnabled && director != null && director.IsTimedMainExam;
        public string Title => Layout == SchoolStageLayout.Hallway ? "학교 복도" : Layout == SchoolStageLayout.Passage ? "연결 통로" : "학교 운동장";
        public int ClaimedCount { get; private set; }
        public string Notice { get; private set; }
        public float NoticeUntil { get; private set; }
        public event Action Rebuilt;
        private SurvivalWaveDirector director;
        private SurvivalRunProgression run;

        private void OnEnable()
        {
            Current = this;
            director = GetComponent<SurvivalWaveDirector>(); run = GetComponent<SurvivalRunProgression>();
            director.RunRestarted += ResetStage;
            ResetStage();
        }

        private void OnDisable()
        {
            if (director != null) director.RunRestarted -= ResetStage;
            if (Current == this) Current = null;
        }

        private void ResetStage()
        {
            Layout = SchoolStageLayout.Schoolyard;
            Geometry = new SchoolStageGeometry(Layout);
            Vector2 a, b, c;
            if (Layout == SchoolStageLayout.Hallway) { a = new Vector2(-22f, 0f); b = new Vector2(20f, 0f); c = new Vector2(42f, 0f); }
            else if (Layout == SchoolStageLayout.Passage) { a = new Vector2(0f, -22f); b = new Vector2(0f, 20f); c = new Vector2(0f, 42f); }
            else { a = new Vector2(0f, 18f); b = new Vector2(18f, 0f); c = new Vector2(-18f, -12f); }
            // Preserve the existing landmark indices. Five fountains surround the starting
            // area at similar travel distances, with space between them and the solid props.
            Discoveries = new[]
            {
                new SchoolDiscovery(a, SchoolDiscoveryKind.Fountain),
                new SchoolDiscovery(b, SchoolDiscoveryKind.Knowledge),
                new SchoolDiscovery(c, SchoolDiscoveryKind.Magnet),
                new SchoolDiscovery(new Vector2(17f, 9f), SchoolDiscoveryKind.Fountain),
                new SchoolDiscovery(new Vector2(11f, -15f), SchoolDiscoveryKind.Fountain),
                new SchoolDiscovery(new Vector2(-11f, -15f), SchoolDiscoveryKind.Fountain),
                new SchoolDiscovery(new Vector2(-17f, 9f), SchoolDiscoveryKind.Fountain)
            };
            ClaimedCount = 0; Notice = null; Rebuilt?.Invoke();
        }

        public void SelectLayout(SchoolStageLayout layout, bool restart = true)
        {
            if (layout != SchoolStageLayout.Schoolyard) return;
            Layout = layout;
            // Reset before starting waves: new spawns use the selected lane geometry immediately.
            Geometry = new SchoolStageGeometry(Layout);
            if (restart) director.RestartRun(); else ResetStage();
        }

        private void Update()
        {
            if (!Active || !director.IsRunning || !director.Player.IsAlive || Time.deltaTime <= 0f || run.ManagementOpen || run.PendingChoices > 0) return;
            for (var i = 0; i < Discoveries.Length; i++) TryClaim(i);
        }

        public bool TryClaim(int index)
        {
            if (!Active || !director.IsRunning || !director.Player.IsAlive || Time.timeScale <= 0f || index < 0 || index >= Discoveries.Length) return false;
            var discovery = Discoveries[index];
            if (discovery.Claimed || Vector2.Distance(director.Player.transform.position, discovery.Position) > 1.05f) return false;
            if (discovery.Kind == SchoolDiscoveryKind.Fountain)
            {
                if (director.Player.Heal(director.Player.ExactMaxHealth * .2d) <= 0d) return false;
                Notice = "시원한 물을 마시고 체력을 회복했어요";
            }
            else if (discovery.Kind == SchoolDiscoveryKind.Knowledge)
            {
                run.DropExplorationKnowledge(discovery.Position);
                Notice = "학습 꾸러미에서 지식 쪽지를 찾았어요";
            }
            else
            {
                run.SpawnExperiencePickup(ExperiencePickupKind.Magnet, discovery.Position);
                Notice = "분실물 꾸러미에서 자석을 찾았어요";
            }
            discovery.Claimed = true; ClaimedCount++; NoticeUntil = Time.unscaledTime + 3f;
            return true;
        }

        public SchoolDiscovery NextDiscovery(Vector2 origin)
        {
            SchoolDiscovery result = null; var distance = float.PositiveInfinity;
            foreach (var item in Discoveries)
            {
                if (item.Claimed || item.Kind == SchoolDiscoveryKind.Fountain && director.Player.ExactCurrentHealth >= director.Player.ExactMaxHealth) continue;
                var candidate = (item.Position - origin).sqrMagnitude;
                if (candidate < distance) { result = item; distance = candidate; }
            }
            return result;
        }

        private static SchoolStageMap For(Component actor)
            => Current != null && Current.Active && Current.gameObject.scene == actor.gameObject.scene ? Current : null;

        public static Vector3 PlaceActor(Component actor, Vector3 point, float radius)
        {
            var map = For(actor); if (map == null) return point;
            var xy = map.Geometry.Place(point, radius); return new Vector3(xy.x, xy.y, point.z);
        }

        public static Vector3 ResolveMovement(Component actor, Vector3 from, Vector3 desired, float radius)
        {
            var map = For(actor); if (map == null) return desired;
            var xy = map.Geometry.Move(from, desired, radius); return new Vector3(xy.x, xy.y, desired.z);
        }

        public static Vector3 Chase(Component actor, Vector3 from, Vector3 goal, float step, float radius)
        {
            var map = For(actor);
            if (map == null) return Vector3.MoveTowards(from, goal, step);
            var safe = map.Geometry.Place(from, radius);
            var waypoint = map.Geometry.Waypoint(safe, goal, radius);
            var desired = Vector2.MoveTowards(safe, waypoint, step);
            var xy = map.Geometry.Move(safe, desired, radius);
            return new Vector3(xy.x, xy.y, from.z);
        }

        public static Vector3 ChaseStep(Component actor, Vector3 from, Vector3 goal, Vector3 desired, float radius)
        {
            var map = For(actor); if (map == null) return desired;
            // Keep the director's crowd separation when the direct route is clear.
            var waypoint = map.Geometry.Waypoint(from, goal, radius);
            if ((waypoint - (Vector2)goal).sqrMagnitude < .0001f)
                return ResolveMovement(actor, from, desired, radius);
            return Chase(actor, from, goal, Vector3.Distance(from, desired), radius);
        }

        public static Vector3 SpawnPoint(Component actor, Vector3 point, Vector3 player)
        {
            var map = For(actor); if (map == null) return point;
            var offset = point - player;
            if (map.Layout == SchoolStageLayout.Hallway && Mathf.Abs(point.y) > SchoolStageGeometry.HalfWidth)
                point = player + new Vector3(Mathf.Sign(offset.y) * Mathf.Max(12f, Mathf.Abs(offset.y)), offset.x * .25f, 0f);
            if (map.Layout == SchoolStageLayout.Passage && Mathf.Abs(point.x) > SchoolStageGeometry.HalfWidth)
                point = player + new Vector3(offset.y * .25f, Mathf.Sign(offset.x) * Mathf.Max(13f, Mathf.Abs(offset.x)), 0f);
            return PlaceActor(actor, point, .5f);
        }

        public static Vector2? ExplorationGoal(Component actor, Vector2 origin)
        {
            var map = For(actor); if (map == null || map.director.CurrentBoss != null) return null;
            var goal = map.NextDiscovery(origin);
            return goal == null ? null : map.Geometry.Waypoint(origin, goal.Position, .35f);
        }

        public static Vector2 RouteGoal(Component actor, Vector2 origin, Vector2 goal)
        { var map = For(actor); return map == null ? goal : map.Geometry.Waypoint(origin, goal, .35f); }
    }
}
