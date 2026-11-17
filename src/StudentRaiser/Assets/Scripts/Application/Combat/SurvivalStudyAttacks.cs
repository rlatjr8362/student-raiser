using System.Collections.Generic;
using UnityEngine;

namespace StudentRaiser
{
    internal sealed class SurvivalStudyAttacks
    {
        private const float SharpRange = 7f;
        private const double SharpStartingDamageMultiplier = .2d;
        private const int SharpBossBonus = 3;
        private const float EraserRadius = 3.4f;
        internal const float HighlighterDuration = 2.5f;
        internal const int HighlighterHits = 2;
        private readonly SurvivalWaveDirector director;
        private readonly List<EnemyHealth> targets = new List<EnemyHealth>();
        private readonly List<EnemyHealth> blastTargets = new List<EnemyHealth>();
        private readonly List<EnemyHealth> expired = new List<EnemyHealth>();
        private readonly Dictionary<EnemyHealth, Mark> marks = new Dictionary<EnemyHealth, Mark>();
        private readonly List<EnemyHealth> legacyMarks = new List<EnemyHealth>();
        private readonly Ring[] rings = new Ring[8];
        private int nextRing;
        private Material ringMaterial;
        private float streakRemaining;
        private float sharpCooldown, highlighterCooldown, eraserCooldown;
        private float sharpInterval, highlighterInterval, eraserInterval;
        private SpriteRenderer sharpIllustration, highlighterIllustration, eraserIllustration;
        private Vector3 sharpFrom, sharpTo;
        private float highlighterRemaining, eraserRemaining;
        private bool resolvingBurst;
        private double burstDamage;
        private SurvivalPermanentProgression permanent;
        private SurvivalRunProgression run;
        private float areaScale=1f,durationScale=1f;
        private int sharpRank,eraserRank;

        public int SharpHitCount { get; private set; }
        public int HighlighterBurstCount { get; private set; }
        public int HighlighterChainHitCount { get; private set; }
        public int EraserPulseCount { get; private set; }
        public int EraserPushCount { get; private set; }

        private sealed class Mark
        {
            public uint Life;
            public int Hits;
            public float Remaining;
        }
        private sealed class Ring
        {
            public LineRenderer Renderer;
            public float Remaining, Duration, Radius;
            public Color Color;
        }

        public SurvivalStudyAttacks(SurvivalWaveDirector director) { this.director = director; }

        internal static double SharpDamage(bool precision, int rank, double student, double equipment, bool boss)
            => (precision ? 22 : 10) * SharpStartingDamageMultiplier + (student + equipment) * .45d + rank * 2d
                + (precision && boss ? SharpBossBonus : 0);

        internal static float SharpInterval(bool precision) => precision ? .85f : 1.25f;

        internal static double HighlighterDamage(bool specialist, int rank, double student, double equipment)
            => (specialist ? 14 : 10) + rank * 2d + (student + equipment)*.45d;

        internal static float HighlighterInterval(bool specialist) => specialist ? 2f : 3.5f;

        internal static double EraserDamage(bool specialist, int rank, double student, double equipment)
            => (specialist ? 10 : 7) + rank * 2d + (student + equipment)*.45d;

        internal static float EraserInterval(bool specialist) => specialist ? 1.6f : 2f;

        internal float GetCastProgress(RunUpgrade id) => id switch
        {
            RunUpgrade.Sharp => WeaponCastTiming.Progress(sharpCooldown, sharpInterval),
            RunUpgrade.Highlighter => WeaponCastTiming.Progress(highlighterCooldown, highlighterInterval),
            RunUpgrade.Eraser => WeaponCastTiming.Progress(eraserCooldown, eraserInterval),
            _ => 0f
        };

        internal void RefreshCastIntervals()
        {
            var build = director.GetComponent<KnowledgeCombatBuild>();
            var hasBuild = build != null && build.isActiveAndEnabled;
            run = director.GetComponent<SurvivalRunProgression>();
            var scale = run != null ? run.CooldownScale : 1f;
            WeaponCastTiming.SetInterval(ref sharpCooldown, ref sharpInterval,
                SharpInterval(hasBuild && build.ActiveBuild == StudyBuild.Precision) * scale);
            WeaponCastTiming.SetInterval(ref highlighterCooldown, ref highlighterInterval,
                HighlighterInterval(hasBuild && build.ActiveBuild == StudyBuild.Highlighter) * scale);
            WeaponCastTiming.SetInterval(ref eraserCooldown, ref eraserInterval,
                EraserInterval(hasBuild && build.ActiveBuild == StudyBuild.Eraser) * scale);
        }

        public void Tick(float deltaTime, int sharp, int sharpPower, int highlighter, int spread,
            int eraser = 0, int eraserPower = 0)
        {
            var dt = Mathf.Max(0f, deltaTime);
            TickVisuals(dt);
            UpdateMarks(dt);
            var build = director.GetComponent<KnowledgeCombatBuild>();
            var newCombat = build != null && build.isActiveAndEnabled;
            permanent = director.GetComponent<SurvivalPermanentProgression>();
            var student = permanent;
            run=director.GetComponent<SurvivalRunProgression>();
            RefreshCastIntervals();
            areaScale=run?.AreaScale??1f;durationScale=run?.DurationScale??1f;
            sharpRank=sharpPower;eraserRank=eraserPower;
            var studentPower = student != null ? student.AppliedStudentDamageBonus : 0;
            if (sharp > 0)
            {
                sharpCooldown = Mathf.Max(0f, sharpCooldown - dt);
                var precision = newCombat && build.ActiveBuild == StudyBuild.Precision;
                var equipment = student != null ? student.AppliedFamilyDamageBonus(WeaponFamily.Precision) : 0d;
                var damage = SharpDamage(precision, sharpPower, studentPower + (student?.AppliedSkillBonus(0) ?? 0), equipment, false);
                if(run!=null&&run.IsEvolved(RunUpgrade.Sharp))damage*=1.2d;
                if (sharpCooldown == 0f && StrikeWithSharp(damage, precision)) sharpCooldown = sharpInterval;
            }
            if (highlighter > 0)
            {
                highlighterCooldown = Mathf.Max(0f, highlighterCooldown - dt);
                var specialist = newCombat && build.ActiveBuild == StudyBuild.Highlighter;
                var equipment = student != null ? student.AppliedFamilyDamageBonus(WeaponFamily.Highlighter) : 0d;
                burstDamage = HighlighterDamage(specialist, spread, studentPower + (student?.AppliedSkillBonus(1) ?? 0), equipment);
                if(run!=null&&run.IsEvolved(RunUpgrade.Highlighter))burstDamage*=1.2d;
                var baseMarkCount = newCombat ? 2 : 3;
                if (highlighterCooldown == 0f && MarkEnemies(baseMarkCount + spread + (run?.ExtraTools??0) + (student?.AppliedSkillAwakening(1) ?? 0), newCombat))
                    highlighterCooldown = highlighterInterval;
            }
            if (eraser > 0 && newCombat)
            {
                eraserCooldown = Mathf.Max(0f, eraserCooldown - dt);
                if (eraserCooldown > 0f) return;

                var specialist = build.ActiveBuild == StudyBuild.Eraser;
                var equipment = student != null ? student.AppliedFamilyDamageBonus(WeaponFamily.Eraser) : 0d;
                var damage = EraserDamage(specialist, eraserPower, studentPower + (student?.AppliedSkillBonus(2) ?? 0), equipment);
                if(run!=null&&run.IsEvolved(RunUpgrade.Eraser))damage*=1.25d;
                eraserCooldown = eraserInterval;
                PulseEraser(damage);
            }
        }

        private bool StrikeWithSharp(double damage, bool precision)
        {
            var origin = director.Player.transform.position + Vector3.up * .25f;
            director.CollectTargets(origin, SharpRange, director.ActiveCount + 1, targets);
            if (targets.Count == 0) return false;
            var direction = (targets[0].AimPoint - origin).normalized;
            if (direction == Vector3.zero) direction = Vector3.up;
            var end = origin + direction * SharpRange;
            foreach (var enemy in targets)
            {
                var width=(.12f+.025f*(sharpRank/2)+.02f*(permanent?.AppliedSkillAwakening(0)??0))*areaScale
                    *(run!=null&&run.IsEvolved(RunUpgrade.Sharp)?1.25f:1f);
                var hit=PencilProjectile.HitsTarget(enemy.HitBounds,origin,end,width);
                if(!hit && (run?.ExtraTools??0)>0)
                    hit=PencilProjectile.HitsTarget(enemy.HitBounds,origin,origin+Quaternion.Euler(0,0,12)*direction*SharpRange,width);
                if(!hit)continue;
                var hitPoint = enemy.AimPoint;
                if (enemy.ApplyDamage(Roll(damage + (precision && enemy == director.CurrentBoss ? SharpBossBonus : 0)), director, RunUpgrade.Sharp) > 0d)
                {
                    SharpHitCount++;
                    KnowledgeSharpHitEffects.PlayHit(director, hitPoint);
                }
            }
            ShowStreak(origin, end);
            KnowledgeSharpHitEffects.PlayCue(director, SkillEffectCue.SharpCast, origin, .35f);
            return true;
        }

        private bool MarkEnemies(int count, bool exploding)
        {
            director.CollectTargets(director.Player.transform.position, SharpRange, count, targets);
            if (targets.Count == 0) return false;
            foreach (var enemy in targets)
            {
                if (exploding)
                {
                    if (marks.TryGetValue(enemy, out var existing) && existing.Life == enemy.LifeVersion)
                        existing.Remaining = HighlighterDuration*durationScale;
                    else
                    {
                        RemoveMark(enemy);
                        marks.Add(enemy, new Mark { Life = enemy.LifeVersion, Remaining = HighlighterDuration*durationScale });
                        enemy.DamageApplied += OnMarkedDamage;
                    }
                    CombatAudio.Play(director, CombatSound.HighlighterMark, enemy.AimPoint);
                }
                else if (!legacyMarks.Contains(enemy)) legacyMarks.Add(enemy);
                enemy.Highlight(HighlighterDuration*durationScale);
            }
            var presentation = director.GetComponent<KnowledgeWeaponPresentation>();
            if (presentation != null && presentation.isActiveAndEnabled && presentation.HighlighterArtwork != null)
            {
                var origin = director.Player.transform.position + Vector3.up * .3f;
                var direction = (targets[0].AimPoint - origin).normalized;
                ShowArtwork(ref highlighterIllustration, "형광펜 표시", presentation.HighlighterArtwork,
                    origin + direction * .7f, direction, .85f);
                highlighterRemaining = .2f;
            }
            return true;
        }

        private void OnMarkedDamage(EnemyHealth source, int damage)
        {
            if (resolvingBurst || damage <= 0 || !marks.TryGetValue(source, out var mark)) return;
            if (mark.Life != source.LifeVersion) { RemoveMark(source); return; }
            mark.Hits++;
            if (mark.Hits < HighlighterHits && source.IsAlive) return;
            var origin = source.AimPoint;
            RemoveMark(source);
            resolvingBurst = true;
            try
            {
                HighlighterBurstCount++;
                var radius=2.6f*areaScale*(run!=null&&run.IsEvolved(RunUpgrade.Highlighter)?1.2f:1f);
                KnowledgeSharpHitEffects.PlayCue(director, SkillEffectCue.HighlighterBurst, origin, .65f);
                // The marked target always takes the full detonation, including a lone boss.
                if (source.IsAlive) source.ApplyDamage(Roll(burstDamage), director, RunUpgrade.Highlighter);
                director.CollectTargets(origin, radius, director.ActiveCount + 1, blastTargets);
                foreach (var enemy in blastTargets)
                {
                    if (enemy == source || !enemy.IsAlive) continue;
                    var chained = marks.TryGetValue(enemy, out var next) && next.Life == enemy.LifeVersion;
                    if (chained)
                    {
                        RemoveMark(enemy);
                        HighlighterChainHitCount++;
                        KnowledgeSharpHitEffects.PlayCue(director, SkillEffectCue.HighlighterBurst, enemy.AimPoint, .5f);
                    }
                    // One bounded chain hop prevents recursive explosions from hiding boss warnings.
                    enemy.ApplyDamage(Roll(chained ? burstDamage : HalfBurstDamage()), director, RunUpgrade.Highlighter);
                }
            }
            finally { resolvingBurst = false; }
        }

        private double HalfBurstDamage()
        {
            var wholeDamage = System.Math.Floor(burstDamage);
            // Keep the existing whole-point rounding and carry the fractional enhancement.
            return System.Math.Max(1d, System.Math.Floor(wholeDamage / 2d) + (burstDamage - wholeDamage) / 2d);
        }

        private void UpdateMarks(float deltaTime)
        {
            expired.Clear();
            foreach (var pair in marks)
            {
                pair.Value.Remaining -= deltaTime;
                if (pair.Key == null || !pair.Key.isActiveAndEnabled || !pair.Key.IsAlive
                    || pair.Key.LifeVersion != pair.Value.Life || pair.Value.Remaining <= 0f) expired.Add(pair.Key);
            }
            foreach (var enemy in expired) RemoveMark(enemy);
        }

        private void RemoveMark(EnemyHealth enemy)
        {
            if (!marks.TryGetValue(enemy, out var mark) || !marks.Remove(enemy)) return;
            if (enemy != null)
            {
                enemy.DamageApplied -= OnMarkedDamage;
                if (mark.Life == enemy.LifeVersion) enemy.ClearHighlight();
            }
        }

        private void PulseEraser(double damage)
        {
            var origin = director.Player.transform.position;
            var radius=EraserRadius*areaScale*(1f+.04f*(eraserRank/2));
            director.CollectTargets(origin, radius + 2f, director.ActiveCount + 1, targets);
            foreach (var enemy in targets)
            {
                var closest = enemy.HitBounds.ClosestPoint(origin);
                if ((closest - origin).sqrMagnitude > radius * radius) continue;
                if (enemy.ApplyDamage(Roll(damage), director, RunUpgrade.Eraser) <= 0) continue;
                var away = (Vector2)(enemy.AimPoint - origin);
                if (away.sqrMagnitude < .001f) away = Vector2.up;
                if (enemy.TryKnockback(away, run!=null&&run.IsEvolved(RunUpgrade.Eraser)?1.44f:1.2f)) EraserPushCount++;
            }
            EraserPulseCount++;
            ShowRing(origin, radius, new Color(.55f, .92f, 1f, .5f), .32f);
            KnowledgeSharpHitEffects.PlayCue(director, SkillEffectCue.EraserWave, origin, radius * 2f);
            var presentation = director.GetComponent<KnowledgeWeaponPresentation>();
            if (presentation != null && presentation.isActiveAndEnabled && presentation.EraserArtwork != null)
            {
                ShowArtwork(ref eraserIllustration, "지우개 파동", presentation.EraserArtwork,
                    origin + Vector3.right * .55f, Vector3.right, .95f);
                eraserRemaining = .28f;
            }
        }

        private double Roll(double damage)
        {
            var scaled = damage * (run?.DamageScale ?? 1f) * (permanent?.AppliedAttackMultiplier ?? 1d);
            return permanent?.RollOutgoingDamage(scaled) ?? scaled;
        }

        private void TickVisuals(float deltaTime)
        {
            if (streakRemaining > 0f)
            {
                streakRemaining -= deltaTime;
                if (sharpIllustration != null)
                {
                    sharpIllustration.transform.position = Vector3.Lerp(sharpFrom, sharpTo, 1f - Mathf.Clamp01(streakRemaining / .14f));
                    if (streakRemaining <= 0f) sharpIllustration.gameObject.SetActive(false);
                }
            }
            if (highlighterRemaining > 0f)
            {
                highlighterRemaining -= deltaTime;
                if (highlighterRemaining <= 0f && highlighterIllustration != null) highlighterIllustration.gameObject.SetActive(false);
            }
            if (eraserRemaining > 0f)
            {
                eraserRemaining -= deltaTime;
                if (eraserRemaining <= 0f && eraserIllustration != null) eraserIllustration.gameObject.SetActive(false);
            }
            foreach (var ring in rings)
            {
                if (ring == null || ring.Remaining <= 0f) continue;
                ring.Remaining = Mathf.Max(0f, ring.Remaining - deltaTime);
                ring.Renderer.gameObject.SetActive(ring.Remaining > 0f);
                var progress = 1f - ring.Remaining / ring.Duration;
                ring.Renderer.transform.localScale = Vector3.one * ring.Radius * Mathf.Lerp(.3f, 1f, progress);
                var color = ring.Color;
                color.a *= 1f - progress;
                ring.Renderer.startColor = ring.Renderer.endColor = color;
            }
        }

        private void ShowRing(Vector3 origin, float radius, Color color, float duration)
        {
            var index = nextRing++ % rings.Length;
            var ring = rings[index];
            if (ring == null)
            {
                if (ringMaterial == null) ringMaterial = new Material(Shader.Find("Sprites/Default")) { name = "Study Attack Outlines" };
                var line = new GameObject("학용품 공격 테두리");
                line.transform.SetParent(director.transform, false);
                var renderer = line.AddComponent<LineRenderer>();
                renderer.sharedMaterial = ringMaterial;
                renderer.useWorldSpace = false;
                renderer.loop = true;
                renderer.positionCount = 32;
                renderer.widthMultiplier = .045f;
                renderer.sortingOrder = -4;
                for (var point = 0; point < 32; point++)
                {
                    var angle = point * Mathf.PI * 2f / 32f;
                    renderer.SetPosition(point, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f));
                }
                ring = new Ring { Renderer = renderer };
                rings[index] = ring;
            }
            ring.Radius = radius;
            ring.Color = color;
            ring.Duration = ring.Remaining = duration;
            ring.Renderer.transform.position = origin;
            ring.Renderer.transform.localScale = Vector3.one * radius * .3f;
            ring.Renderer.startColor = ring.Renderer.endColor = color;
            ring.Renderer.gameObject.SetActive(true);
        }

        private void ShowStreak(Vector3 origin, Vector3 end)
        {
            // The mechanical pencil itself travels; do not draw a solid blue beam underneath it.
            var direction = end - origin;
            streakRemaining = .14f;
            var presentation = director.GetComponent<KnowledgeWeaponPresentation>();
            if (presentation != null && presentation.isActiveAndEnabled && presentation.SharpArtwork != null)
            {
                sharpFrom = origin;
                sharpTo = end;
                ShowArtwork(ref sharpIllustration, "샤프 관통 그림", presentation.SharpArtwork, origin, direction, .9f);
            }
        }

        private void ShowArtwork(ref SpriteRenderer illustration, string name, Sprite sprite,
            Vector3 position, Vector3 direction, float size)
        {
            if (illustration == null)
            {
                var visual = new GameObject(name);
                visual.transform.SetParent(director.transform, false);
                illustration = visual.AddComponent<SpriteRenderer>();
                illustration.sortingOrder = 6;
            }
            illustration.sprite = sprite;
            illustration.transform.position = position;
            illustration.transform.rotation = Quaternion.Euler(0, 0,
                Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 45f);
            illustration.transform.localScale = Vector3.one * size;
            illustration.gameObject.SetActive(true);
        }



        public void ResetStatistics()
        {
            SharpHitCount = HighlighterBurstCount = HighlighterChainHitCount = EraserPulseCount = EraserPushCount = 0;
        }

        public void Reset()
        {
            sharpCooldown = highlighterCooldown = eraserCooldown = streakRemaining = highlighterRemaining = eraserRemaining = 0f;
            sharpInterval = highlighterInterval = eraserInterval = 0f;
            if (sharpIllustration != null) sharpIllustration.gameObject.SetActive(false);
            if (highlighterIllustration != null) highlighterIllustration.gameObject.SetActive(false);
            if (eraserIllustration != null) eraserIllustration.gameObject.SetActive(false);
            foreach (var pair in marks)
            {
                if (pair.Key == null) continue;
                pair.Key.DamageApplied -= OnMarkedDamage;
                if (pair.Value.Life == pair.Key.LifeVersion) pair.Key.ClearHighlight();
            }
            marks.Clear();
            foreach (var enemy in legacyMarks) if (enemy != null) enemy.ClearHighlight();
            legacyMarks.Clear();
            foreach (var ring in rings)
                if (ring != null) { ring.Remaining = 0; ring.Renderer.gameObject.SetActive(false); }
            if (director.Player != null) director.Player.ClearShield();
        }

        public void Dispose()
        {
            Reset();
            if (sharpIllustration != null) Object.Destroy(sharpIllustration.gameObject);
            if (highlighterIllustration != null) Object.Destroy(highlighterIllustration.gameObject);
            if (eraserIllustration != null) Object.Destroy(eraserIllustration.gameObject);
            foreach (var ring in rings) if (ring != null) Object.Destroy(ring.Renderer.gameObject);
            if (ringMaterial != null) Object.Destroy(ringMaterial);
        }
    }
}

