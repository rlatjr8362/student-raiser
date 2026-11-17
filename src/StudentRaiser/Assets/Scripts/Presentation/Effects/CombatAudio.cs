using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StudentRaiser
{
    // First 34 names deliberately match SkillEffectCue. The lookup below uses names, not ordinal casts.
    public enum CombatSound
    {
        SharpCast, HighlighterMark, HighlighterBurst, EraserWave,
        CompassCast, CompassHit, PlaneCast, PlaneHit, InkImpact, InkHit,
        ChalkCast, ChalkHit, StaticHit, BellWave, TrailPaint, AxisCast, AxisHit,
        AppleImpact, GuardPulse, HealingPulse, Heal, RicochetHit, Revive,
        DavidImpact, MarbleImpact, NuclearImpact, TimeCast, TimeRewind, TimeHit, PlayerHit,
        MobCharge, MobShotImpact, MobDefeat, HealingPulseHit,
        PencilLaunch, PencilHit, SharpHit, DavidWarning, MarbleWarning, NuclearWarning,
        TimeWarning, TimeReverseWarning, MobChargeWarning, MobSpellWarning, ShieldBlock,
        MobShieldBlock, RunnerDefeat, GuardDefeat, ChargerDefeat, RangedDefeat,
        ExperiencePickup, ExperienceSweep, KnowledgeLevelUp
    }

    public static class CombatAudioPreferences
    {
        private const string MuteKey = "StudentRaiser.CombatAudioMuted";
        private const string LevelKey = "StudentRaiser.CombatAudioAttenuation";
        private static bool? muted;
        private static int? level;
        public static bool Enabled
        {
            get => !(muted ??= GamePreferences.GetInt(MuteKey) == 1);
            set { if (Enabled == value) return; muted = !value; GamePreferences.SetInt(MuteKey, value ? 0 : 1); GamePreferences.Save(); CombatAudio.RefreshAll(); }
        }
        // New saves default to 70%; store attenuation so absent keys retain that default.
        public static int VolumePercent
        {
            get => level ??= Mathf.Clamp(70 - GamePreferences.GetInt(LevelKey), 0, 100);
            set { var next = Mathf.Clamp(value, 0, 100); if (VolumePercent == next) return; level = next; GamePreferences.SetInt(LevelKey, 70 - level.Value); GamePreferences.Save(); CombatAudio.RefreshAll(); }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetCache() { muted = null; level = null; }
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(SurvivalWaveDirector))]
    [DefaultExecutionOrder(5000)]
    public sealed class CombatAudio : MonoBehaviour
    {
        public const int VoiceLimit = 16;
        private const int OrdinaryVoiceLimit = 12;
        [Serializable] public sealed class Definition
        {
            public string cue;
            public string[] clips;
            public float volume, interval;
            public int priority, limit;
            public bool muted;
            [NonSerialized] internal AudioClip[] loaded;
            [NonSerialized] internal double nextTime;
            [NonSerialized] internal int previous = -1;
        }
        [Serializable] private sealed class Catalog { public Definition[] sounds; }
        private sealed class Voice
        {
            public AudioSource source;
            public CombatSound cue;
            public Component owner;
            public float gain;
            public double until;
            public int priority;
            public bool active;
            public bool feedback;
            public bool sourcePaused;
        }
        private static readonly Dictionary<Scene, CombatAudio> Scenes = new Dictionary<Scene, CombatAudio>();
        private static readonly CombatSound[] EffectSounds = MapEffects();
        private readonly Dictionary<CombatSound, Definition> definitions = new Dictionary<CombatSound, Definition>();
        private readonly Voice[] voices = new Voice[VoiceLimit];
        private readonly System.Random random = new System.Random(73129);
        private SurvivalWaveDirector director;
        private SurvivalRunProgression run;
        private KnowledgeSkillEffectSettings effectDefinitions;
        private bool paused, appPaused;
        private double duckUntil;
        private double pickupDuckUntil, nextPickupAt, levelFeedbackAt;
        private int pendingPickups, pendingLevels;
        internal int PlayedCount { get; private set; }
        internal int RejectedCount { get; private set; }
        internal int ActiveVoiceCount { get; private set; }
        internal int PeakVoiceCount { get; private set; }
        internal float GainSum { get; private set; }
        internal readonly Dictionary<CombatSound, int> PlayedByCue = new Dictionary<CombatSound, int>();
        internal IReadOnlyDictionary<CombatSound, Definition> Definitions => definitions;
        private static bool IsFeedback(CombatSound cue) => cue == CombatSound.ExperiencePickup
            || cue == CombatSound.ExperienceSweep || cue == CombatSound.KnowledgeLevelUp;

        internal static void ExperienceCollected(Component owner, int count, int levels)
        {
            if (owner == null || count <= 0 || !Scenes.TryGetValue(owner.gameObject.scene, out var audio) || audio == null
                || !CombatAudioPreferences.Enabled || CombatAudioPreferences.VolumePercent <= 0) return;
            // Batch this frame's actual pickups. XP value never changes the number of overlapping voices.
            audio.pendingPickups = Mathf.Min(32, audio.pendingPickups + count);
            audio.pendingLevels += levels;
        }

        private static CombatSound[] MapEffects()
        {
            var values = (SkillEffectCue[])Enum.GetValues(typeof(SkillEffectCue));
            var result = new CombatSound[values.Length];
            foreach (var cue in values) result[(int)cue] = (CombatSound)Enum.Parse(typeof(CombatSound), cue.ToString());
            return result;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetScenes() => Scenes.Clear();

        internal static CombatAudio GetOrCreate(SurvivalWaveDirector owner)
            => !Application.isPlaying || owner == null ? null : owner.TryGetComponent<CombatAudio>(out var audio)
                ? audio : owner.gameObject.AddComponent<CombatAudio>();

        internal static void PlayEffect(Component owner, SkillEffectCue cue, Vector3 point, float duration)
        {
            var sound = EffectSounds[(int)cue];
            if (cue == SkillEffectCue.GuardPulse && duration > 0f && duration <= .25f) sound = CombatSound.ShieldBlock;
            if (cue == SkillEffectCue.MobDefeat && owner is SurvivalMob mob)
                sound = mob.Role switch
                {
                    ExamMobRole.Runner => CombatSound.RunnerDefeat, ExamMobRole.Guard => CombatSound.GuardDefeat,
                    ExamMobRole.Charger => CombatSound.ChargerDefeat, ExamMobRole.Ranged => CombatSound.RangedDefeat,
                    _ => CombatSound.MobDefeat
                };
            Play(owner, sound, point);
        }

        internal static bool Play(Component owner, CombatSound sound, Vector3 point)
            => owner != null && Scenes.TryGetValue(owner.gameObject.scene, out var audio) && audio != null
                && audio.TryPlay(sound, point, owner);

        internal static bool HasService(Component owner)
            => owner != null && Scenes.TryGetValue(owner.gameObject.scene, out var audio) && audio != null;

        internal static void CancelWarning(Component owner)
        {
            if (owner == null || !Scenes.TryGetValue(owner.gameObject.scene, out var audio) || audio == null) return;
            foreach (var voice in audio.voices)
                if (voice != null && voice.active && voice.priority == 3 && voice.owner == owner) audio.Stop(voice);
        }

        private void OnEnable()
        {
            director = GetComponent<SurvivalWaveDirector>();
            run = GetComponent<SurvivalRunProgression>();
            effectDefinitions = KnowledgeSkillEffectSettings.Load();
            Scenes[gameObject.scene] = this;
            if (definitions.Count == 0)
            {
                var text = Resources.Load<TextAsset>("CombatAudio/catalog");
                if (text != null)
                    foreach (var definition in JsonUtility.FromJson<Catalog>(text.text).sounds)
                    {
                        var cue = (CombatSound)Enum.Parse(typeof(CombatSound), definition.cue);
                        definition.loaded = new AudioClip[definition.clips.Length];
                        for (var i = 0; i < definition.clips.Length; i++)
                            definition.loaded[i] = Resources.Load<AudioClip>("CombatAudio/Clips/" + definition.clips[i]);
                        definitions.Add(cue, definition);
                    }
            }
            for (var i = 0; i < voices.Length; i++)
            {
                if (voices[i] != null) continue;
                var child = new GameObject("Combat sound " + i);
                child.transform.SetParent(transform, false);
                var source = child.AddComponent<AudioSource>();
                source.playOnAwake = false; source.loop = false; source.spatialBlend = 0f;
                source.dopplerLevel = 0f; source.reverbZoneMix = 0f;
                voices[i] = new Voice { source = source };
            }
            director.RunStarting += StopAll;
            director.RunEnded += StopAll;
        }

        internal bool TryPlay(CombatSound cue, Vector3 point, Component owner = null)
        {
            var feedback = IsFeedback(cue);
            var now = feedback ? Time.unscaledTimeAsDouble : Time.timeAsDouble;
            if (!isActiveAndEnabled || NotebookOpening.BlocksGameAudio || !CombatAudioPreferences.Enabled || CombatAudioPreferences.VolumePercent == 0
                || !feedback && Time.timeScale <= 0f || appPaused
                || !director.IsRunning && !(feedback && director.Phase == SurvivalPhase.Victory)
                || !definitions.TryGetValue(cue, out var definition) || definition.muted || now < definition.nextTime)
            { RejectedCount++; return false; }
            var distance = director.Player == null ? 0f : Vector2.Distance(point, director.Player.transform.position);
            if (distance > (definition.priority >= 2 ? 22f : 13f)) { RejectedCount++; return false; }
            int active = 0, ordinary = 0, same = 0;
            Voice free = null, victim = null;
            foreach (var voice in voices)
            {
                if (Finished(voice)) Stop(voice);
                if (!voice.active) { free ??= voice; continue; }
                active++; if (voice.priority < 2) ordinary++;
                if (voice.cue == cue) same++;
                if (voice.priority < definition.priority && (victim == null || voice.priority < victim.priority
                    || voice.priority == victim.priority && voice.until < victim.until)) victim = voice;
            }
            if (same >= definition.limit || definition.priority < 2 && ordinary >= OrdinaryVoiceLimit)
            { RejectedCount++; return false; }
            var selected = free ?? victim;
            if (selected == null) { RejectedCount++; return false; }
            var index = random.Next(definition.loaded.Length);
            if (definition.loaded.Length > 1 && index == definition.previous) index = (index + 1) % definition.loaded.Length;
            var clip = definition.loaded[index];
            if (clip == null) { RejectedCount++; return false; }
            definition.previous = index;
            Stop(selected);
            var evolved = false;
            if ((int)cue < EffectSounds.Length && run != null)
            {
                var effect = effectDefinitions?.Find((SkillEffectCue)Array.IndexOf(EffectSounds, cue));
                evolved = effect != null && effect.UsesEvolution && run.IsEvolved(effect.Weapon);
            }
            // This RNG is private: cosmetic variation never consumes gameplay's UnityEngine.Random.
            var pitch = 1f + ((float)random.NextDouble() - .5f) * .07f;
            if (owner is SurvivalMob mob) pitch *= Mathf.Lerp(1.08f, .90f, (mob.Rank - 1) / 14f);
            if (evolved) pitch *= .94f;
            selected.source.clip = clip;
            selected.source.pitch = pitch;
            selected.source.panStereo = feedback || director.Player == null ? 0f
                : Mathf.Clamp((point.x - director.Player.transform.position.x) / 12f, -.35f, .35f);
            selected.source.priority = 200 - definition.priority * 45;
            selected.gain = definition.volume * (evolved ? 1.06f : 1f)
                * Mathf.Lerp(1f, .35f, Mathf.InverseLerp(3f, 16f, distance));
            selected.priority = definition.priority; selected.owner = owner; selected.cue = cue;
            selected.feedback = feedback;
            selected.sourcePaused = false;
            selected.until = now + clip.length / pitch; selected.active = true;
            definition.nextTime = now + definition.interval;
            if (!feedback && definition.priority >= 2) duckUntil = Math.Max(duckUntil, now + Math.Min(clip.length / pitch, .4f));
            if (feedback) pickupDuckUntil = Time.unscaledTimeAsDouble + .18;
            Mix();
            selected.source.Play();
            PlayedCount++;
            PlayedByCue.TryGetValue(cue, out var count); PlayedByCue[cue] = count + 1;
            return true;
        }

        private void LateUpdate()
        {
            FlushExperienceFeedback();
            var shouldPause = Time.timeScale <= 0f || appPaused;
            if (shouldPause != paused)
            {
                paused = shouldPause;
                foreach (var voice in voices)
                    if (voice.active && !voice.feedback)
                    {
                        if (paused) voice.source.Pause(); else voice.source.UnPause();
                        voice.sourcePaused = paused;
                    }
            }
            foreach (var voice in voices)
                if (Finished(voice)) Stop(voice);
            Mix();
        }

        private void FlushExperienceFeedback()
        {
            var now = Time.unscaledTimeAsDouble;
            if (pendingPickups > 0 && now >= nextPickupAt)
            {
                var cue = pendingPickups >= 5 ? CombatSound.ExperienceSweep : CombatSound.ExperiencePickup;
                var point = director.Player != null ? director.Player.transform.position : transform.position;
                TryPlay(cue, point, director);
                pendingPickups = 0;
                nextPickupAt = now + .095;
                if (pendingLevels > 0) levelFeedbackAt = now + .16;
            }
            // Let the just-collected page finish when a level-up card pauses combat.
            if (pendingLevels > 0 && pendingPickups == 0 && now >= levelFeedbackAt)
            {
                TryPlay(CombatSound.KnowledgeLevelUp, director.Player.transform.position, director);
                pendingLevels = 0;
            }
        }

        private float Duck(Voice voice)
        {
            if (voice.feedback || voice.priority >= 2) return 1f;
            if (Time.timeAsDouble < duckUntil) return .75f;
            return Time.unscaledTimeAsDouble < pickupDuckUntil ? .78f : 1f;
        }

        private void Mix()
        {
            float sum = 0f;
            ActiveVoiceCount = 0;
            foreach (var voice in voices)
            {
                if (voice == null || !voice.active) continue;
                ActiveVoiceCount++;
                sum += voice.gain * Duck(voice);
            }
            PeakVoiceCount = Mathf.Max(PeakVoiceCount, ActiveVoiceCount);
            // Sum bound supplies headroom even for perfectly correlated, simultaneous impacts.
            var master = CombatAudioPreferences.Enabled ? CombatAudioPreferences.VolumePercent / 100f : 0f;
            var headroom = Mathf.Min(1f, .85f / Mathf.Max(.001f, sum));
            GainSum = 0f;
            foreach (var voice in voices)
            {
                if (voice == null || !voice.active) continue;
                voice.source.volume = voice.gain * master * headroom
                    * Duck(voice);
                GainSum += voice.source.volume;
            }
        }

        // Audio may begin after a slow first VFX/shader frame. The source owns playback completion;
        // game-time deadlines can otherwise stop a short clip before the audio system mixes it.
        private static bool Finished(Voice voice)
            => voice.active && !voice.sourcePaused && !voice.source.isPlaying;

        private void Stop(Voice voice) { voice.source.Stop(); voice.active = false; voice.sourcePaused = false; voice.owner = null; voice.source.clip = null; }
        internal void StopAll()
        {
            foreach (var voice in voices) if (voice != null) Stop(voice);
            foreach (var definition in definitions.Values) definition.nextTime = 0;
            duckUntil = pickupDuckUntil = nextPickupAt = levelFeedbackAt = 0;
            pendingPickups = pendingLevels = 0;
            ActiveVoiceCount = 0; GainSum = 0;
        }
        internal static void RefreshAll()
        {
            foreach (var audio in Scenes.Values)
                if (audio != null) { if (!CombatAudioPreferences.Enabled || CombatAudioPreferences.VolumePercent == 0) audio.StopAll(); else audio.Mix(); }
        }
        private void OnApplicationPause(bool value) { appPaused = value; if (value) StopAll(); }
        private void OnDisable()
        {
            StopAll();
            if (director != null) { director.RunStarting -= StopAll; director.RunEnded -= StopAll; }
            if (Scenes.TryGetValue(gameObject.scene, out var current) && current == this) Scenes.Remove(gameObject.scene);
        }
    }
}
