using System.Collections.Generic;
using UnityEngine;

namespace StudentRaiser
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SurvivalPermanentProgression))]
    public sealed class KnowledgeScenePresentation : MonoBehaviour
    {
        [SerializeField, Min(.1f)] private float studentVisualHeight = 1.6f;
        [SerializeField] private Texture2D studentArtwork;

        private SpriteRenderer body;
        private SpriteRenderer illustration;
        private SpriteRenderer wing, spirit;
        private SpriteRenderer answerBox;
        private SurvivalPermanentProgression permanent;
        private Sprite studentSprite;
        private Color restingColor;
        private bool previousHidden;
        private SurvivalWaveDirector director;
        private KnowledgeStudentThrow throwing;
        private readonly List<KnowledgeActorFacing> facingActors = new List<KnowledgeActorFacing>();
        private readonly List<DavidSlamPresentation> davidSlams = new List<DavidSlamPresentation>();

        public SpriteRenderer StudentRenderer => illustration;
        public KnowledgeActorFacing StudentFacing { get; private set; }
        internal Texture2D StudentArtwork => studentArtwork;

        private void OnEnable()
        {
            director = GetComponent<SurvivalWaveDirector>();
            permanent = GetComponent<SurvivalPermanentProgression>();
            var student = studentArtwork != null ? studentArtwork : Resources.Load<Texture2D>("KnowledgeUI/StudentHero");
            if (director == null || director.Player == null || student == null) return;
            body = director.Player.GetComponent<SpriteRenderer>();
            if (body == null) return;
            restingColor = body.color;
            previousHidden = body.forceRenderingOff;
            body.forceRenderingOff = true;
            if (illustration == null)
            {
                studentSprite = Sprite.Create(student, new Rect(0, 0, student.width, student.height),
                    new Vector2(.5f, .40f), student.height / studentVisualHeight, 0, SpriteMeshType.FullRect);
                studentSprite.name = "Knowledge test student illustration";
                var visual = new GameObject("Student illustration - visual only");
                visual.transform.SetParent(body.transform, false);
                // Cancel the placeholder's nonuniform scale to keep the source illustration's proportions.
                var scale = body.transform.lossyScale;
                visual.transform.localScale = new Vector3(1f / Mathf.Max(.01f, Mathf.Abs(scale.x)),
                    1f / Mathf.Max(.01f, Mathf.Abs(scale.y)), 1f);
                illustration = visual.AddComponent<SpriteRenderer>();
                illustration.sprite = studentSprite;
                illustration.sortingLayerID = body.sortingLayerID;
                illustration.sortingOrder = body.sortingOrder;
            }
            illustration.enabled = true;
            if (StudentFacing == null)
            {
                StudentFacing = illustration.gameObject.AddComponent<KnowledgeActorFacing>();
                StudentFacing.ConfigureStudent(illustration, director.Player, GetComponent<SurvivalRunProgression>().Weapon);
                facingActors.Add(StudentFacing);
            }
            foreach (var facing in facingActors) if (facing != null) facing.enabled = true;
            foreach (var attack in davidSlams) if (attack != null) attack.enabled = true;
            if(throwing==null)throwing=illustration.gameObject.AddComponent<KnowledgeStudentThrow>();
            throwing.Configure(illustration,director.Player,GetComponent<SurvivalRunProgression>().Weapon);
            // Bosses start inactive, so register all scene actors once. Pool-created mobs join below.
            foreach (var enemy in FindObjectsByType<EnemyHealth>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (enemy.gameObject.scene == gameObject.scene && enemy.GetComponent<SurvivalMob>() == null)
                    RegisterFacing(enemy);
            RegisterMobs();
        }

        private void LateUpdate()
        {
            if (body == null || illustration == null) return;
            illustration.color = body.color == restingColor ? Color.white : body.color;
            illustration.transform.localPosition = Vector3.zero;
            UpdateSupportVisual(SupportSlot.Wing, ref wing, illustration.flipX ? .36f : -.36f, .16f, false);
            UpdateSupportVisual(SupportSlot.Spirit, ref spirit, illustration.flipX ? 1.03f : -1.03f,
                .67f + Mathf.Sin(Time.time * 3.6f) * .11f, true);
            UpdateAnswerBox();
            RegisterMobs();
        }

        private void UpdateAnswerBox()
        {
            if (director.Dungeon.Kind != DungeonKind.Defense || !director.IsRunning)
            {
                if (answerBox != null) answerBox.enabled = false;
                return;
            }
            if (answerBox == null)
            {
                var artwork = Resources.Load<Texture2D>("KnowledgeUI/AnswerBoxV3");
                if (artwork == null) return;
                var visual = new GameObject("Answer box - visual only");
                visual.transform.SetParent(transform, false);
                answerBox = visual.AddComponent<SpriteRenderer>();
                answerBox.sprite = Sprite.Create(artwork, new Rect(0, 0, artwork.width, artwork.height),
                    Vector2.one * .5f, artwork.width / 1.5f, 0, SpriteMeshType.FullRect);
                answerBox.sortingLayerID = illustration.sortingLayerID;
                answerBox.sortingOrder = illustration.sortingOrder - 1;
            }
            answerBox.transform.position = director.AnswerBoxPosition;
            answerBox.color = Color.Lerp(new Color(.83f, .44f, .4f), Color.white,
                (float)director.AnswerBoxHealth / SpecialExamRules.AnswerBoxMaxHealth);
            answerBox.enabled = true;
        }

        private void UpdateSupportVisual(SupportSlot slot, ref SpriteRenderer view, float x, float y, bool companion)
        {
            var id = permanent.AppliedSupportEquipped(slot);
            if (id < 0 || !director.IsRunning)
            {
                if (view != null) view.enabled = false;
                return;
            }
            if (view == null)
            {
                var visual = new GameObject(companion ? "Equipped spirit - visual only" : "Equipped wing - visual only");
                visual.transform.SetParent(illustration.transform, false);
                view = visual.AddComponent<SpriteRenderer>();
                view.sortingLayerID = illustration.sortingLayerID;
                view.sortingOrder = illustration.sortingOrder - 1;
                view.transform.localScale = Vector3.one * (companion ? .79f : 1.18f);
            }
            var sprite = KnowledgeSupportIcons.Get(id);
            if (view.sprite != sprite) view.sprite = sprite;
            view.flipX = illustration.flipX;
            view.transform.localPosition = new Vector3(x, y, 0);
            view.enabled = true;
        }

        private void RegisterMobs()
        {
            foreach (var mob in director.ActiveMobs)
                if (mob != null && mob.IsSpawned)
                {
                    RegisterFacing(mob.Health);
                    if (!mob.TryGetComponent<KnowledgeEnemyHealthBar>(out _))
                        mob.gameObject.AddComponent<KnowledgeEnemyHealthBar>();
                }
        }

        private void RegisterFacing(EnemyHealth enemy)
        {
            if (enemy == null || enemy.TryGetComponent<KnowledgeActorFacing>(out _)) return;
            var renderer = enemy.GetComponent<SpriteRenderer>();
            if (renderer == null) return;
            var facing = enemy.gameObject.AddComponent<KnowledgeActorFacing>();
            facing.ConfigureEnemy(renderer, enemy, director.Player);
            facingActors.Add(facing);
            if (enemy.TryGetComponent<BossSlamAttack>(out var slam)
                && !enemy.TryGetComponent<MarbleEruptionAttack>(out _)
                && !enemy.TryGetComponent<OppenheimerCriticalChainAttack>(out _)
                && !enemy.TryGetComponent<EinsteinTimeAttack>(out _))
            {
                var attack = enemy.GetComponent<DavidSlamPresentation>();
                if (attack == null) attack = enemy.gameObject.AddComponent<DavidSlamPresentation>();
                attack.Configure(renderer, slam); davidSlams.Add(attack);
            }
        }

        private void OnDisable()
        {
            if(throwing!=null)throwing.enabled=false;
            if (body != null) body.forceRenderingOff = previousHidden;
            if (illustration != null) illustration.enabled = false;
            if (wing != null) wing.enabled = false;
            if (spirit != null) spirit.enabled = false;
            if (answerBox != null) answerBox.enabled = false;
            foreach (var facing in facingActors) if (facing != null) facing.enabled = false;
            foreach (var attack in davidSlams) if (attack != null) attack.enabled = false;
        }

        private void OnDestroy()
        {
            if (illustration != null) Destroy(illustration.gameObject);
            if (studentSprite != null) Destroy(studentSprite);
            if (answerBox != null)
            {
                Destroy(answerBox.sprite);
                Destroy(answerBox.gameObject);
            }
            foreach (var facing in facingActors) if (facing != null) Destroy(facing);
        }
    }
}
