using UnityEngine;

namespace StudentRaiser
{
    // Reused geometry, never changes the floor artwork or creates gameplay hazards.
    public sealed class SlamGroundFracture : MonoBehaviour
    {
        private const int RayCount = 9, Nodes = 6;
        public const float Duration = 1.6f;
        private Material material;
        private Mesh chipMesh, dustMesh, craterMesh;
        private LineRenderer[] edges, seams;
        private Vector3[][] paths;
        private MeshRenderer[] chips, dust;
        private MeshRenderer crater;
        private MaterialPropertyBlock block;
        private float age = Duration, radius;
        private int strike;
        public bool IsVisible => age < Duration;
        public Vector3 WorldPoint => transform.position;
        public float Age => age;

        public void Play(Vector3 point, float damageRadius)
        {
            EnsureReady(); transform.position = point; radius = Mathf.Clamp(damageRadius * .6f, .9f, 3f);
            age = 0f; strike++;
            for (var i = 0; i < RayCount; i++)
            {
                var angle = i * Mathf.PI * 2f / RayCount + .13f + Mathf.Sin(strike * .73f + i) * .08f;
                var length = radius * (.76f + (i % 4) * .08f);
                paths[i][0] = Vector3.zero;
                for (var j = 1; j < Nodes; j++)
                {
                    var turn = angle + Mathf.Sin(j * 2.7f + i * 1.9f) * .14f;
                    var distance = length * j / (Nodes - 1);
                    paths[i][j] = new Vector3(Mathf.Cos(turn) * distance, Mathf.Sin(turn) * distance * .68f, 0);
                }
                var start = paths[i][3]; var branchAngle = angle + (i % 2 == 0 ? .72f : -.76f);
                for (var j = 0; j < Nodes; j++)
                    paths[RayCount+i][j] = start + new Vector3(Mathf.Cos(branchAngle + (j%2)*.16f),
                        Mathf.Sin(branchAngle + (j%2)*.16f) * .68f, 0) * (length * .36f * j / (Nodes-1));
            }
            ApplyFrame();
        }

        private void Update() => Advance(Time.deltaTime);
        public void Advance(float deltaTime)
        {
            if (age >= Duration || edges == null) return;
            age = Mathf.Min(Duration, age + Mathf.Max(0f, deltaTime)); ApplyFrame();
        }
        public void Clear()
        {
            age = Duration;
            if (edges == null) return;
            foreach (var line in edges) line.enabled = false;
            foreach (var line in seams) line.enabled = false;
            foreach (var item in chips) item.enabled = false;
            foreach (var item in dust) item.enabled = false;
            crater.enabled = false;
        }

        private void ApplyFrame()
        {
            if (age >= Duration) { Clear(); return; }
            var fade = 1f - Mathf.InverseLerp(1.05f, Duration, age);
            for (var i = 0; i < paths.Length; i++)
            {
                var progress = Mathf.Clamp01((age + .012f - (i >= RayCount ? .045f : 0f)) / .13f);
                edges[i].enabled = seams[i].enabled = progress > 0f;
                for (var j = 0; j < Nodes; j++)
                {
                    var segment = progress * (Nodes-1);
                    var index = Mathf.Min(j, Mathf.FloorToInt(segment));
                    var p = index >= Nodes-1 ? paths[i][Nodes-1]
                        : Vector3.Lerp(paths[i][index], paths[i][index+1], j <= segment ? 0f : segment-index);
                    edges[i].SetPosition(j, p); seams[i].SetPosition(j, p);
                }
                var glow = 1f - Mathf.Clamp01(age / .10f);
                edges[i].startColor = edges[i].endColor = new Color(.10f,.075f,.055f,fade*.95f);
                seams[i].startColor = seams[i].endColor = Color.Lerp(new Color(.25f,.18f,.11f,fade*.85f),
                    new Color(1f,.83f,.46f,fade),glow);
            }
            crater.enabled = true; crater.transform.localScale = new Vector3(.46f,.22f,1);
            Paint(crater,new Color(.13f,.10f,.075f,fade*.84f));
            var debrisTime = Mathf.Clamp01(age/.55f);
            for (var i=0;i<RayCount;i++)
            {
                var angle=i*Mathf.PI*2f/RayCount+.2f;
                var distance=radius*(.09f+debrisTime*(.48f+(i%3)*.15f));
                chips[i].transform.localPosition=new Vector3(Mathf.Cos(angle)*distance,
                    Mathf.Sin(angle)*distance*.68f+Mathf.Sin(debrisTime*Mathf.PI)*(.32f+(i%3)*.1f),0);
                chips[i].transform.localScale=Vector3.one*(.04f+(i%3)*.025f);
                chips[i].transform.localRotation=Quaternion.Euler(0,0,i*47+debrisTime*230);
                chips[i].enabled=age<.55f; Paint(chips[i],new Color(.64f,.52f,.35f,1f-debrisTime));
                var puff=Mathf.Clamp01(age/.7f);
                dust[i].transform.localPosition=new Vector3(Mathf.Cos(angle)*radius*(.12f+puff*.68f),
                    Mathf.Sin(angle)*radius*(.08f+puff*.37f)+.07f,0);
                dust[i].transform.localScale=new Vector3(.18f+puff*.6f,.12f+puff*.22f,1);
                dust[i].enabled=age<.7f;Paint(dust[i],new Color(.77f,.68f,.49f,(1f-puff)*.10f));
            }
        }

        private void EnsureReady()
        {
            if (material != null) return;
            material=new Material(Shader.Find("Sprites/Default")){name="David fracture material"};
            block=new MaterialPropertyBlock(); paths=new Vector3[RayCount*2][];
            edges=new LineRenderer[paths.Length];seams=new LineRenderer[paths.Length];
            for(var i=0;i<paths.Length;i++)
            {
                paths[i]=new Vector3[Nodes];
                edges[i]=Line("Crack dark edge", i < RayCount ? .075f : .048f, 0);
                seams[i]=Line("Crack inner seam", i < RayCount ? .027f : .016f, 1);
            }
            chipMesh=Polygon("Chipped stone",5);dustMesh=Polygon("Dust puff",12);craterMesh=Polygon("Impact dent",9);
            chips=new MeshRenderer[RayCount];dust=new MeshRenderer[RayCount];
            for(var i=0;i<RayCount;i++){chips[i]=Shape("Flying stone",chipMesh,4);dust[i]=Shape("Ground dust",dustMesh,2);}
            crater=Shape("Ball contact dent",craterMesh,-1);Clear();
        }
        private LineRenderer Line(string name,float width,int order)
        {
            var child=new GameObject(name);child.transform.SetParent(transform,false);
            var line=child.AddComponent<LineRenderer>();line.sharedMaterial=material;line.useWorldSpace=false;
            line.positionCount=Nodes;line.widthMultiplier=width;line.sortingOrder=order;line.numCapVertices=1;
            return line;
        }
        private MeshRenderer Shape(string name,Mesh mesh,int order)
        {
            var child=new GameObject(name);child.transform.SetParent(transform,false);
            child.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=child.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.sortingOrder=order;
            return renderer;
        }
        private static Mesh Polygon(string name,int count)
        {
            var vertices=new Vector3[count+1];var colors=new Color[count+1];var triangles=new int[count*3];
            for(var i=0;i<=count;i++)colors[i]=Color.white;
            for(var i=0;i<count;i++)
            {
                var angle=i*Mathf.PI*2f/count;var uneven=1f-(i%3)*.09f;
                vertices[i+1]=new Vector3(Mathf.Cos(angle)*uneven,Mathf.Sin(angle)*uneven,0);
                triangles[i*3]=0;triangles[i*3+1]=i+1;triangles[i*3+2]=(i+1)%count+1;
            }
            var mesh=new Mesh{name=name,vertices=vertices,colors=colors,triangles=triangles};mesh.RecalculateBounds();return mesh;
        }
        private void Paint(Renderer renderer,Color color){block.SetColor("_Color",color);renderer.SetPropertyBlock(block);}
        private void OnDisable()=>Clear();
        private void OnDestroy(){Destroy(material);Destroy(chipMesh);Destroy(dustMesh);Destroy(craterMesh);}
    }
}
