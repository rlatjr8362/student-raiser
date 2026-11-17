using System.Collections.Generic;
using UnityEngine;

namespace StudentRaiser
{
    // Stable antialiased icon textures. Drawing icons never rotates the global IMGUI matrix.
    internal static class KnowledgeHudIcons
    {
        public const int Close=5;
        private static readonly Texture2D[] icons=new Texture2D[6];
        private readonly struct Stroke
        {
            public readonly Vector2 A,B;
            public Stroke(Vector2 a,Vector2 b){A=a;B=b;}
        }
        public static Texture2D Get(int kind)
        {
            if(icons[kind]!=null)return icons[kind];
            var strokes=new List<Stroke>();
            void Line(float x1,float y1,float x2,float y2)=>strokes.Add(new Stroke(new Vector2(x1,y1),new Vector2(x2,y2)));
            void Outline(float x,float y,float width,float height,float radius)
            {
                var centers=new[]{new Vector2(x+radius,y+radius),new Vector2(x+width-radius,y+radius),
                    new Vector2(x+width-radius,y+height-radius),new Vector2(x+radius,y+height-radius)};
                for(var corner=0;corner<4;corner++)
                for(var step=0;step<10;step++)
                {
                    var a=(180f+corner*90+step*9)*Mathf.Deg2Rad;
                    var b=(180f+corner*90+(step+1)*9)*Mathf.Deg2Rad;
                    strokes.Add(new Stroke(centers[corner]+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius,
                        centers[corner]+new Vector2(Mathf.Cos(b),Mathf.Sin(b))*radius));
                }
                Line(x+radius,y,x+width-radius,y);Line(x+width,y+radius,x+width,y+height-radius);
                Line(x+radius,y+height,x+width-radius,y+height);Line(x,y+radius,x,y+height-radius);
            }
            if(kind==0){Outline(8,1,10,10,5);Outline(3,15,20,10,5);}
            else if(kind==1){Outline(3,6,20,19,4);Outline(9,1,8,6,2);Line(7,16,19,16);}
            else if(kind==2){Outline(2,3,22,20,2);Line(13,4,13,22);Line(5,8,10,8);Line(16,8,21,8);Line(5,12,10,12);}
            else if(kind==3){Outline(7,1,12,14,4);Line(13,15,13,24);Line(6,24,20,24);Line(3,5,3,11);Line(3,11,7,14);Line(23,5,23,11);Line(23,11,19,14);}
            else if(kind==4){Outline(3,7,20,18,3);Outline(8,1,10,12,5);}
            else {Line(5,5,21,21);Line(21,5,5,21);}
            const int size=96;
            var pixels=new Color32[size*size];
            for(var y=0;y<size;y++)for(var x=0;x<size;x++)
            {
                var point=new Vector2((x+.5f)*28f/size-1f,27f-(y+.5f)*28f/size);
                var nearest=float.MaxValue;
                foreach(var stroke in strokes)
                {
                    var delta=stroke.B-stroke.A;
                    var t=Mathf.Clamp01(Vector2.Dot(point-stroke.A,delta)/Mathf.Max(.0001f,delta.sqrMagnitude));
                    nearest=Mathf.Min(nearest,(point-stroke.A-delta*t).magnitude);
                }
                var alpha=1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(kind==Close?.9f:.64f,kind==Close?1.25f:.99f,nearest));
                pixels[y*size+x]=new Color(1f,1f,1f,alpha);
            }
            var texture=new Texture2D(size,size,TextureFormat.RGBA32,false){name="HUD icon "+kind,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            texture.SetPixels32(pixels);texture.Apply(false,true);icons[kind]=texture;return texture;
        }
        public static void Draw(Rect rect,int kind,Color color)
        {
            var previous=GUI.color;GUI.color=color;
            GUI.DrawTexture(rect,Get(kind),ScaleMode.ScaleToFit,true);GUI.color=previous;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            for(var i=0;i<icons.Length;i++){if(icons[i]!=null)Object.Destroy(icons[i]);icons[i]=null;}
        }
    }
}
