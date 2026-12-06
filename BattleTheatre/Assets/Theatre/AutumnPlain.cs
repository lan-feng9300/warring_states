using System.Collections.Generic;
using UnityEngine;
using WarringStates.BattleCore.FieldBattle;

namespace Hexi
{
    internal sealed class AutumnPlain
    {
        readonly List<Vector3> points=new List<Vector3>();
        readonly List<Color32> colors=new List<Color32>();
        readonly List<int> indices=new List<int>();
        readonly System.Random rng=new System.Random(718);
        float R(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());
        void Poly(Color c,params Vector2[] p){int start=points.Count;foreach(var v in p){points.Add(new Vector3(v.x,v.y,6));colors.Add(c);}
            for(int i=1;i+1<p.Length;i++){indices.Add(start);indices.Add(start+i);indices.Add(start+i+1);}}
        void Band(float y,float top,Color bottom,Color high){
            Poly(bottom,new Vector2(-100,y),new Vector2(100,y),new Vector2(100,top),new Vector2(-100,top));
            colors[colors.Count-1]=high;colors[colors.Count-2]=high;
        }
        void Beam(Vector2 a,Vector2 b,float w,Color c){var n=Vector2.Perpendicular(b-a).normalized*w;Poly(c,a+n,b+n,b-n,a-n);}
        void Ridge(float y,float height,float seed,string hex){
            var c=Cutout.Ink(hex);float last=y;
            for(int i=-100;i<100;i++){float k=(Mathf.PerlinNoise((i+103)*.075f,seed)*.7f+Mathf.PerlinNoise((i+103)*.24f,seed)*.3f)*height+y;
                Poly(c,new Vector2(i,-10),new Vector2(i+1,-10),new Vector2(i+1,k),new Vector2(i,last));last=k;}
        }
        void Pine(Vector2 p,float h,Color dark){
            Beam(p,p+Vector2.up*h,h*.035f,dark);
            for(int i=0;i<3;i++){float y=h*(.17f+i*.19f),w=h*(.31f-i*.055f);
                Poly(dark,p+new Vector2(-w,y),p+new Vector2(.035f*h,y+h*.46f),p+new Vector2(w*.88f,y+.035f*h));}
        }
        void Drift(Vector2 center,float rx,float ry,Color c){
            for(int i=0;i<24;i++){float t=i*Mathf.PI/12,n=(i+1)*Mathf.PI/12;
                Poly(c,center,center+new Vector2(Mathf.Cos(t)*rx,Mathf.Sin(t)*ry),center+new Vector2(Mathf.Cos(n)*rx,Mathf.Sin(n)*ry));}
        }
        public void Build(Transform parent,CoverPatch[] woods){
            Band(-60,55,Cutout.Ink("d0ad83"),Cutout.Ink("99aca9"));
            Drift(new Vector2(17,15.2f),1.65f,1.65f,Cutout.Ink("f6d7a0"));
            Ridge(11,6,2,"a0a69b"); Ridge(10,4.8f,7,"8e9689");Ridge(8.9f,4.3f,18,"727e70");
            Band(-42,10.6f,Cutout.Ink("8d805b"),Cutout.Ink("d1bc91"));
            for(int i=0;i<240;i++){float x=R(-47,47),y=R(9.5f,10.8f);Pine(new Vector2(x,y),R(.3f,1.3f),Cutout.Ink("737e65"));}
            // Earthen ramparts and timber watchtowers on the far ridge.
            var wall=Cutout.Ink("837b63");Beam(new Vector2(-35,10),new Vector2(-3,10.4f),.09f,wall);
            for(int i=0;i<4;i++){
                Vector2 p=new Vector2(-29+i*7.6f,10.15f+i*.09f);
                Poly(wall,p+new Vector2(-.55f,0),p+new Vector2(.65f,0),p+new Vector2(.36f,1.2f),p+new Vector2(-.4f,1.2f));
                Poly(Cutout.Ink("595f52"),p+new Vector2(-.9f,1.1f),p+new Vector2(-.22f,1.54f),p+new Vector2(.25f,1.54f),p+new Vector2(.9f,1.1f));
            }
            for(int i=0;i<260;i++){float y=R(-18,9.8f),x=R(-43,43);
                Drift(new Vector2(x,y),R(.25f,2.1f),R(.035f,.16f),new Color(.42f,.38f,.22f,R(.024f,.09f)));}
            // Worn tracks and dry grass are fixed scenery, independent of simulation RNG.
            for(int i=0;i<2900;i++){var p=new Vector2(R(-45,45),R(-18,10));
                float h=R(.055f,.20f);Color c=new Color(.34f,.34f,.20f,R(.11f,.31f));
                for(int j=0;j<3;j++)Poly(c,p+new Vector2(.037f*j,0),p+new Vector2(j*.08f-.04f,h*(1-.13f*j)),p+new Vector2(.037f*j+.035f,0));}
            foreach(var w in woods){
                var a=Theatre.FieldPoint((float)w.Left,(float)w.Near);var b=Theatre.FieldPoint((float)w.Right,(float)w.Near);
                var c=Theatre.FieldPoint((float)w.Right,(float)w.Far);var d=Theatre.FieldPoint((float)w.Left,(float)w.Far);
                Poly(new Color(.12f,.25f,.18f,.40f),a,b,c,d);
                for(int i=0;i<76;i++){var p=Theatre.FieldPoint(R((float)w.Left,(float)w.Right),R((float)w.Near,(float)w.Far));
                    Pine(p,R(.3f,1.05f),new Color(.20f,.31f,.22f,.68f));}
            }
            for(int i=0;i<120;i++){float x=R(-39,39),y=R(-16,-10);Pine(new Vector2(x,y),R(.65f,2.45f),Cutout.Ink("59654a"));}
            var mesh=new Mesh{name="秋原与远山",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
            mesh.SetVertices(points);mesh.SetColors(colors);mesh.SetTriangles(indices,0);mesh.RecalculateBounds();
            var go=new GameObject("河西秋原");go.transform.SetParent(parent);go.AddComponent<MeshFilter>().sharedMesh=mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial=new Material(Resources.Load<Shader>("FieldInk"));
        }
    }
}
