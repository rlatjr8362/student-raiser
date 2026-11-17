using System;
using UnityEngine;

namespace StudentRaiser
{
    [DisallowMultipleComponent, DefaultExecutionOrder(2200)]
    public sealed class KnowledgeStudentThrow : MonoBehaviour
    {
        private const string ThrowFolder = "KnowledgeThrowV2";
        private const int ReleasePose = 4;
        private const float PreparationStart = .48f;

        [Serializable] private sealed class Hand { public float x, y, angle; }
        [Serializable] private sealed class Sheet { public Hand[] hands; }
        [Serializable] private sealed class BodyJoints
        {
            public float upperHeightScale, overlap;
            public Vector2[] upperWaists, legWaists;
        }
        private SpriteRenderer source, upper, lower, held, hidden;
        private KnowledgeActorWalk walking;
        private PencilAutoAttack weapon;
        private PlayerHealth player;
        private ActorWalkClip clip, legsClip;
        private Sheet sheet;
        private BodyJoints bodyJoints;
        private Func<Vector3> previousOrigin;
        private Func<float> previousScale;
        private bool configured, bound, previousHidden, active, preparing, releasePending;
        public bool IsThrowing => active;
        public bool HeldPencilVisible => held != null && held.enabled;
        public int PoseIndex { get; private set; }
        public bool FacingRight { get; private set; } = true;
        public Vector3 HandWorldPosition { get; private set; }
        internal float HeldPencilWorldScale => held==null? .8f : Mathf.Abs(held.transform.lossyScale.x);
        public SpriteRenderer UpperRenderer => upper;
        public SpriteRenderer LowerRenderer => lower;

        internal void Configure(SpriteRenderer renderer, PlayerHealth target, PencilAutoAttack attack)
        {
            Unbind();
            source=renderer;player=target;weapon=attack;walking=renderer.GetComponent<KnowledgeActorWalk>();
            clip=ActorWalkClip.Load("student-throw",ThrowFolder);
            legsClip=ActorWalkClip.Load("student-legs","KnowledgeThrowV1");
            var text=Resources.Load<TextAsset>(ThrowFolder+"/student-throw-clip");
            sheet=text==null?null:JsonUtility.FromJson<Sheet>(text.text);
            var joints=Resources.Load<TextAsset>(ThrowFolder+"/student-body-joints");
            bodyJoints=joints==null?null:JsonUtility.FromJson<BodyJoints>(joints.text);
            configured=clip!=null && legsClip!=null && sheet!=null && sheet.hands!=null && sheet.hands.Length==8
                && bodyJoints!=null && bodyJoints.upperHeightScale>0f
                && bodyJoints.upperWaists?.Length==8 && bodyJoints.legWaists?.Length==8;
            enabled=true;Bind();
        }

        private void OnEnable(){if(configured)Bind();}
        private void Bind()
        {
            if(!configured||bound)return;
            previousOrigin=weapon.ProjectileOrigin;
            previousScale=weapon.ProjectileVisualScale;
            weapon.ProjectileOrigin=()=>HandWorldPosition;
            weapon.ProjectileVisualScale=()=>HeldPencilWorldScale;
            weapon.VolleyPreparing+=BeginWindup;
            weapon.VolleyStarting+=Release;
            weapon.AttackReset+=ResetPose;
            bound=true;
        }
        private void Unbind()
        {
            if(!bound||weapon==null)return;
            weapon.VolleyPreparing-=BeginWindup;
            weapon.VolleyStarting-=Release;weapon.AttackReset-=ResetPose;
            weapon.ProjectileOrigin=previousOrigin;bound=false;
            weapon.ProjectileVisualScale=previousScale;
        }
        private void BeginWindup(EnemyHealth target)
        {
            active = true;
            preparing = true;
            MatchBodyFacing();
        }

        private void Release(EnemyHealth target)
        {
            active = true;
            preparing = false;
            releasePending = true;
            MatchBodyFacing();
            // Use the releasing hand as the origin before the weapon spawns the projectile.
            DrawUpper(ReleasePose, false);
        }

        private void MatchBodyFacing()
        {
            // KnowledgeActorFacing resolves movement before this presentation's LateUpdate.
            // Throwing uses the same direction as the walking body, including between volleys.
            FacingRight = !source.flipX;
        }
        private void LateUpdate() => RefreshPresentation();
        internal void RefreshPresentation()
        {
            RestoreBase();
            if(!configured||!active||!player.IsAlive||!source.enabled||!weapon.isActiveAndEnabled)
            {Hide();return;}
            MatchBodyFacing();
            var progress = weapon.AttackCycleProgress;
            if (preparing) progress = Mathf.Lerp(PreparationStart, 1f, weapon.FirstVolleyWindupProgress);
            // Keep the release pose for the spawn frame even if the cooldown advanced past it.
            if (releasePending) progress = 0f;
            releasePending = false;
            var pose = progress switch
            {
                < .09f => ReleasePose,
                < .23f => 5, // Follow through.
                < .36f => 6, // Relax the wrist and bring the elbow back.
                < PreparationStart => 7, // Return to the ready position.
                < .62f => 0,
                < .74f => 1, // Lift the pencil beside the cheek.
                < .89f => 2, // Bring the hand back.
                _ => 3 // Lead with the elbow before releasing.
            };
            DrawUpper(pose, progress >= PreparationStart);
        }

        private SpriteRenderer MakeRenderer(string name,int order)
        {
            var child=new GameObject(name);child.transform.SetParent(source.transform,false);
            var renderer=child.AddComponent<SpriteRenderer>();renderer.sortingLayerID=source.sortingLayerID;
            renderer.sortingOrder=source.sortingOrder+order;return renderer;
        }
        private void DrawUpper(int index,bool hasPencil)
        {
            DrawLegs();
            if(upper==null)upper=MakeRenderer("Pencil throw - upper body",1);
            if(held==null)held=MakeRenderer("Pencil in throwing hand",2);
            PoseIndex=index;
            upper.sprite=clip.Frames[index];upper.sharedMaterial=source.sharedMaterial;upper.color=source.color;
            upper.flipX=!FacingRight;
            var original=source.sprite;
            var size=original.rect.size/original.pixelsPerUnit;
            var scale=size.y*bodyJoints.upperHeightScale;
            upper.transform.localScale=Vector3.one*scale;
            var legFrame=walking!=null&&walking.IsShowing?walking.CurrentFrame:legsClip.Frames.Length-1;
            var pelvis=lower.transform.localPosition+SpriteJoint(lower,bodyJoints.legWaists[legFrame]);
            // Attach the shirt hem to the actual waistband, not to the walking head/ground pivot.
            // A small overlap hides the cut edge while leaving the pelvis and thighs visible.
            upper.transform.localPosition=pelvis-SpriteJoint(upper,bodyJoints.upperWaists[index])
                -Vector3.up*(size.y*bodyJoints.overlap);
            upper.enabled=true;
            var hand=sheet.hands[index];var sprite=upper.sprite;
            var local=new Vector3((hand.x*sprite.rect.width-sprite.pivot.x)/sprite.pixelsPerUnit*(FacingRight?1f:-1f),
                (hand.y*sprite.rect.height-sprite.pivot.y)/sprite.pixelsPerUnit,0f);
            HandWorldPosition=upper.transform.TransformPoint(local);
            held.sprite=weapon.ProjectileArtwork;held.sharedMaterial=source.sharedMaterial;held.color=source.color;
            held.transform.position=HandWorldPosition;
            held.transform.localRotation=Quaternion.Euler(0f,0f,(FacingRight?hand.angle:180f-hand.angle)-45f);
            if(held.sprite!=null)held.transform.localScale=Vector3.one*(size.y*.18f/Mathf.Max(.01f,held.sprite.bounds.size.y));
            held.enabled=hasPencil&&held.sprite!=null;
        }

        private void DrawLegs()
        {
            RestoreBase();
            var basis=walking!=null&&walking.IsShowing?walking.WalkingRenderer:source;
            if(basis==null||basis.sprite==null)return;
            if(lower==null)lower=MakeRenderer("Pencil throw - walking legs",0);
            var original=source.sprite;
            var size=original.rect.size/original.pixelsPerUnit;
            lower.transform.SetParent(source.transform,false);
            lower.transform.localPosition=new Vector3((original.rect.width*legsClip.SourceAnchorX-original.pivot.x)
                /original.pixelsPerUnit*(FacingRight?1f:-1f),
                (original.rect.height*legsClip.SourceGroundY-original.pivot.y)/original.pixelsPerUnit,0f);
            lower.transform.localScale=Vector3.one*(size.y*legsClip.HeightScale);
            lower.sprite=legsClip.Frames[basis!=source?walking.CurrentFrame:legsClip.Frames.Length-1];
            lower.sharedMaterial=basis.sharedMaterial;lower.color=source.color;
            lower.flipX=!FacingRight;lower.enabled=true;
            hidden=basis;previousHidden=basis.forceRenderingOff;basis.forceRenderingOff=true;
        }
        private static Vector3 SpriteJoint(SpriteRenderer renderer,Vector2 pixel)
        {
            var sprite=renderer.sprite;
            return Vector3.Scale(renderer.transform.localScale,new Vector3(
                (pixel.x-sprite.pivot.x)/sprite.pixelsPerUnit*(renderer.flipX?-1f:1f),
                (pixel.y-sprite.pivot.y)/sprite.pixelsPerUnit,0f));
        }
        private void RestoreBase()
        {
            if(hidden!=null)
                hidden.forceRenderingOff=hidden==source&&walking!=null&&walking.IsShowing ? true : previousHidden;
            hidden=null;
        }
        private void Hide(){if(upper!=null)upper.enabled=false;if(lower!=null)lower.enabled=false;if(held!=null)held.enabled=false;}
        private void ResetPose(){active=false;preparing=false;releasePending=false;RestoreBase();Hide();}
        private void OnDisable(){Unbind();ResetPose();}
        private void OnDestroy()
        {
            Unbind();ResetPose();
            if(upper!=null)Destroy(upper.gameObject);if(lower!=null)Destroy(lower.gameObject);if(held!=null)Destroy(held.gameObject);
        }
    }
}
