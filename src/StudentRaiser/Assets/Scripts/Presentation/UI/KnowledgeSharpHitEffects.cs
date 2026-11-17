using System.Collections.Generic;
using CartoonFX;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StudentRaiser
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SurvivalWaveDirector))]
    public sealed class KnowledgeSharpHitEffects : MonoBehaviour
    {
        private const float MaximumLifetime = 10f;
        private const int PencilLaunchLimit = 8;
        private const int PencilHitLimit = 24;
        private const int PencilSortingOrderOffset = 5;
        private const int MaximumSkillEffects = 64;
        private static readonly Dictionary<Scene, KnowledgeSharpHitEffects> SceneEffects = new Dictionary<Scene, KnowledgeSharpHitEffects>();
        private readonly List<Effect> sharpPool = new List<Effect>();
        private readonly List<Effect> pencilLaunchPool = new List<Effect>();
        private readonly List<Effect> pencilHitPool = new List<Effect>();
        private SurvivalWaveDirector director;
        private KnowledgeSharpHitSettings settings;
        private KnowledgePencilEffectSettings pencilSettings;
        private KnowledgeSkillEffectSettings skillSettings;
        private readonly Dictionary<(SkillEffectCue Cue, bool Evolved), List<Effect>> skillPools = new Dictionary<(SkillEffectCue, bool), List<Effect>>();
        private readonly Dictionary<SkillEffectCue, float> nextSkillTimes = new Dictionary<SkillEffectCue, float>();
        private int activeSkillEffects;

        private sealed class Effect
        {
            public GameObject Root;
            public GameObject Prefab;
            public ParticleSystem[] Particles;
            public CFXR_Effect[] Controllers;
            public float[] SimulationSpeeds;
            public bool Active, Preview, Skill;
            public float Age;
            public Transform Follow;
            public Vector3 FollowOffset;
            public bool Shield;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSceneEffects() => SceneEffects.Clear();

        internal static bool PlayCue(Component source, SkillEffectCue cue, Vector3 point,
            float diameter = 1f, float duration = 0f)
        {
            CombatAudio.PlayEffect(source, cue, point, duration);
            if (source == null || !SceneEffects.TryGetValue(source.gameObject.scene, out var effects)
                || effects == null) return false;
            return effects.PlaySkill(cue, point, diameter, duration);
        }

        private bool PlaySkill(SkillEffectCue cue, Vector3 point, float diameter, float duration)
        {
            var definition = skillSettings != null ? skillSettings.Find(cue) : null;
            if (definition == null || activeSkillEffects >= MaximumSkillEffects
                || nextSkillTimes.TryGetValue(cue, out var next) && Time.time < next) return false;
            var evolved = definition.UsesEvolution && director.TryGetComponent<SurvivalRunProgression>(out var run)
                && run.IsEvolved(definition.Weapon);
            var key = (cue, evolved);
            if (!skillPools.TryGetValue(key, out var pool))
            {
                pool = new List<Effect>();
                skillPools.Add(key, pool);
            }
            var speed = duration > 0f ? definition.Duration / Mathf.Max(.05f, duration) : 1f;
            var prefab = evolved && definition.EvolvedPrefab != null ? definition.EvolvedPrefab : definition.Prefab;
            if (!Play(pool, prefab, definition.Scale * Mathf.Max(.05f, diameter),
                definition.MaximumConcurrent, definition.SortingOrderOffset, point, false, speed, true,
                cue == SkillEffectCue.GuardPulse || cue == SkillEffectCue.Heal || cue == SkillEffectCue.Revive
                    ? director.Player.transform : null, cue == SkillEffectCue.GuardPulse && duration > .25f)) return false;
            nextSkillTimes[cue] = Time.time + definition.MinimumInterval;
            return true;
        }

        public static KnowledgeSharpHitEffects GetOrCreate(SurvivalWaveDirector owner)
        {
            if (!Application.isPlaying || owner == null) return null;
            return owner.TryGetComponent<KnowledgeSharpHitEffects>(out var effects)
                ? effects : owner.gameObject.AddComponent<KnowledgeSharpHitEffects>();
        }

        internal static void PlayHit(SurvivalWaveDirector owner, Vector3 point)
        {
            // Keep the illustration prototype's effects out of older combat scenes.
            if (owner == null || !owner.TryGetComponent<KnowledgeWeaponPresentation>(out var presentation)
                || !presentation.isActiveAndEnabled) return;
            GetOrCreate(owner)?.PlaySharp(point, false);
        }

        private void OnEnable()
        {
            director = GetComponent<SurvivalWaveDirector>();
            CombatAudio.GetOrCreate(director);
            settings = KnowledgeSharpHitSettings.Load();
            pencilSettings = KnowledgePencilEffectSettings.Load();
            skillSettings = KnowledgeSkillEffectSettings.Load();
            SceneEffects[gameObject.scene] = this;
            director.RunRestarted += RecycleAll;
            director.RunEnded += RecycleAll;
        }

        public void Reload()
        {
            ClearPool(sharpPool);
            ClearPool(pencilLaunchPool);
            ClearPool(pencilHitPool);
            foreach (var pool in skillPools.Values) ClearPool(pool);
            skillPools.Clear();
            nextSkillTimes.Clear();
            settings = KnowledgeSharpHitSettings.Load();
            pencilSettings = KnowledgePencilEffectSettings.Load();
            skillSettings = KnowledgeSkillEffectSettings.Load();
        }

        internal static void ReloadAll()
        {
            foreach (var effects in SceneEffects.Values)
                if (effects != null) effects.Reload();
        }

        public bool PreviewAt(Vector3 point) => PlaySharp(point, true);

        internal void PlayPencilLaunch(Vector3 point)
        {
            CombatAudio.Play(this, CombatSound.PencilLaunch, point);
            if (pencilSettings != null)
                Play(pencilLaunchPool, pencilSettings.LaunchPrefab, pencilSettings.LaunchScale,
                    PencilLaunchLimit, PencilSortingOrderOffset, point);
        }

        internal void PlayPencilHit(Vector3 point)
        {
            CombatAudio.Play(this, CombatSound.PencilHit, point);
            if (pencilSettings != null)
                Play(pencilHitPool, pencilSettings.HitPrefab, pencilSettings.HitScale,
                    PencilHitLimit, PencilSortingOrderOffset, point);
        }

        internal void StopPencilEffects()
        {
            RecyclePool(pencilLaunchPool);
            RecyclePool(pencilHitPool);
        }

        private bool PlaySharp(Vector3 point, bool preview)
        {
            if (!preview) CombatAudio.Play(this, CombatSound.SharpHit, point);
            return settings != null && Play(sharpPool, settings.Prefab, settings.WorldScale,
                settings.MaximumConcurrent, settings.SortingOrderOffset, point, preview);
        }

        private bool Play(List<Effect> pool, GameObject prefab, float scale, int maximumConcurrent,
            int sortingOrderOffset, Vector3 point, bool preview = false, float speed = 1f, bool skill = false,
            Transform follow = null, bool shield = false)
        {
            if (!Application.isPlaying || !isActiveAndEnabled || prefab == null) return false;
            if (pool.Count > 0 && pool[0].Prefab != prefab) ClearPool(pool);

            var effect = pool.Find(item => !item.Active && item.Root != null);
            if (effect == null)
            {
                if (pool.Count >= maximumConcurrent) return false;
                effect = CreateEffect(prefab, sortingOrderOffset);
                if (effect == null) return false;
                pool.Add(effect);
            }

            effect.Root.transform.position = point;
            effect.Root.transform.rotation = prefab.transform.rotation;
            effect.Root.transform.localScale = prefab.transform.localScale * scale;
            effect.Age = 0f;
            effect.Preview = preview;
            effect.Follow = follow;
            effect.FollowOffset = follow != null ? point - follow.position : Vector3.zero;
            effect.Shield = shield;
            for (var i = 0; i < effect.Particles.Length; i++)
            {
                var main = effect.Particles[i].main;
                // The preview can be inspected while an upgrade card pauses combat.
                main.useUnscaledTime = preview;
                main.simulationSpeed = effect.SimulationSpeeds[i] * speed;
            }
            effect.Root.SetActive(true);
            foreach (var particle in effect.Particles)
                if (particle.gameObject.activeInHierarchy) particle.Play(false);
            effect.Active = true;
            effect.Skill = skill;
            if (skill) activeSkillEffects++;
            return true;
        }

        private Effect CreateEffect(GameObject prefab, int sortingOrderOffset)
        {
            var root = Instantiate(prefab, transform);
            root.name = prefab.name + " (Combat Effect)";
            root.SetActive(false);
            var effect = new Effect
            {
                Root = root,
                Prefab = prefab,
                Particles = root.GetComponentsInChildren<ParticleSystem>(true),
                Controllers = root.GetComponentsInChildren<CFXR_Effect>(true)
            };
            if (effect.Particles.Length == 0)
            {
                Destroy(root);
                return null;
            }
            effect.SimulationSpeeds = new float[effect.Particles.Length];
            foreach (var controller in effect.Controllers)
            {
                controller.clearBehavior = CFXR_Effect.ClearBehavior.None;
                if (controller.cameraShake != null) controller.cameraShake.enabled = false;
            }
            for (var i = 0; i < effect.Particles.Length; i++)
            {
                var particle = effect.Particles[i];
                particle.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = particle.main;
                effect.SimulationSpeeds[i] = main.simulationSpeed;
                main.loop = false;
                main.stopAction = ParticleSystemStopAction.None;
            }
            var body = director.Player != null ? director.Player.GetComponent<SpriteRenderer>() : null;
            foreach (var renderer in root.GetComponentsInChildren<ParticleSystemRenderer>(true))
            {
                if (body != null) renderer.sortingLayerID = body.sortingLayerID;
                renderer.sortingOrder += (body != null ? body.sortingOrder : 0) + sortingOrderOffset;
            }
            return effect;
        }

        private void LateUpdate()
        {
            TickPool(sharpPool);
            TickPool(pencilLaunchPool);
            TickPool(pencilHitPool);
            foreach (var pool in skillPools.Values) TickPool(pool);
        }

        private void TickPool(List<Effect> pool)
        {
            foreach (var effect in pool)
            {
                if (!effect.Active || effect.Root == null) continue;
                if (effect.Shield && (director.Player.ShieldSecondsRemaining <= 0f || director.Player.Shield <= 0))
                { Recycle(effect); continue; }
                if (effect.Follow != null) effect.Root.transform.position = effect.Follow.position + effect.FollowOffset;
                effect.Age += effect.Preview ? Time.unscaledDeltaTime : Time.deltaTime;
                if (effect.Preview)
                    foreach (var controller in effect.Controllers)
                        if (controller.isActiveAndEnabled) controller.Animate(effect.Age);
                var alive = false;
                foreach (var particle in effect.Particles) alive |= particle.IsAlive(false);
                if (effect.Age >= MaximumLifetime || (!alive && effect.Age > .1f)) Recycle(effect);
            }
        }

        private void Recycle(Effect effect)
        {
            if (effect.Active && effect.Skill) activeSkillEffects--;
            if (effect.Root != null)
            {
                foreach (var particle in effect.Particles)
                    particle.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                effect.Root.SetActive(false);
            }
            effect.Active = false;
            effect.Skill = false;
        }

        private void RecycleAll()
        {
            RecyclePool(sharpPool);
            StopPencilEffects();
            foreach (var pool in skillPools.Values) RecyclePool(pool);
            nextSkillTimes.Clear();
        }

        private void RecyclePool(List<Effect> pool)
        {
            foreach (var effect in pool) Recycle(effect);
        }

        private void ClearPool(List<Effect> pool)
        {
            RecyclePool(pool);
            foreach (var effect in pool)
            {
                if (effect.Root == null) continue;
                if (Application.isPlaying) Destroy(effect.Root);
                else DestroyImmediate(effect.Root);
            }
            pool.Clear();
        }

        private void OnDisable()
        {
            if (SceneEffects.TryGetValue(gameObject.scene, out var current) && current == this)
                SceneEffects.Remove(gameObject.scene);
            if (director != null)
            {
                director.RunRestarted -= RecycleAll;
                director.RunEnded -= RecycleAll;
            }
            ClearPool(sharpPool);
            ClearPool(pencilLaunchPool);
            ClearPool(pencilHitPool);
            foreach (var pool in skillPools.Values) ClearPool(pool);
            skillPools.Clear();
            nextSkillTimes.Clear();
        }
    }
}
