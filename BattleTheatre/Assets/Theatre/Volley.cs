using System.Collections.Generic;
using UnityEngine;

namespace Hexi
{
    internal sealed class Volley
    {
        struct Arrow {public Vector2 A,B;public float Age,Duration,Height;}
        struct Spark {public Vector2 Origin,Velocity;public float Age;}
        readonly List<Spark> sparks=new List<Spark>();
        public void Clash(Vector2 point){
            for(int i=0;i<10;i++)sparks.Add(new Spark{Origin=point+Random.insideUnitCircle*.28f,
                Velocity=new Vector2(Random.Range(-2.3f,2.3f),Random.Range(.4f,2.9f))});
        }
        readonly List<Arrow> arrows=new List<Arrow>();
        readonly List<Vector3> vertices=new List<Vector3>();
        readonly List<Color32> colors=new List<Color32>();
        readonly List<int> tris=new List<int>();
        readonly Mesh mesh;
        public int Airborne{get;private set;}
        public Volley(Transform parent){
            var go=new GameObject("抛物线箭群");go.transform.SetParent(parent);mesh=new Mesh{name="飞矢"};mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh=mesh;var r=go.AddComponent<MeshRenderer>();
            r.sharedMaterial=new Material(Resources.Load<Shader>("FieldInk")){renderQueue=3100};r.sortingOrder=4200;
        }
        public void Fire(Vector2 a,Vector2 b,bool highlight){
            int count=highlight?84:54;
            for(int i=0;i<count;i++){
                var stripe=Random.Range(-1.5f,1.5f);var offset=new Vector2(Random.Range(-1.1f,1.1f),stripe);
                arrows.Add(new Arrow{A=a+offset+Vector2.up*.95f,B=b+offset+Random.insideUnitCircle*.68f,
                    Age=-i/(float)count*.95f,Duration=Random.Range(1.35f,1.67f),Height=Random.Range(3.6f,5.8f)});
            }
        }
        void Tri(Vector2 a,Vector2 b,Vector2 c,Color32 tint){
            int i=vertices.Count;vertices.Add(a);vertices.Add(b);vertices.Add(c);colors.Add(tint);colors.Add(tint);colors.Add(tint);tris.Add(i);tris.Add(i+1);tris.Add(i+2);
        }
        public void Animate(float dt){
            Airborne=0;vertices.Clear();colors.Clear();tris.Clear();var dark=new Color32(34,35,30,255);
            for(int i=arrows.Count-1;i>=0;i--){
                var a=arrows[i];a.Age+=dt;if(a.Age>=a.Duration){arrows.RemoveAt(i);continue;}arrows[i]=a;if(a.Age<0)continue;
                Airborne++;float t=a.Age/a.Duration;var p=Vector2.Lerp(a.A,a.B,t)+Vector2.up*(4*a.Height*t*(1-t));
                var d=(a.B-a.A+Vector2.up*(4*a.Height*(1-2*t))).normalized;var n=Vector2.Perpendicular(d);
                // A round black point leads a tapered shaft. Both follow the tangent of the arc.
                var head=p+d*.085f;float radius=.091f;
                for(int j=0;j<6;j++){
                    float a0=j*Mathf.PI/3,a1=(j+1)*Mathf.PI/3;
                    Tri(head,head+new Vector2(Mathf.Cos(a0),Mathf.Sin(a0))*radius,
                        head+new Vector2(Mathf.Cos(a1),Mathf.Sin(a1))*radius,dark);
                }
                Tri(p+n*.045f,p-d*.39f,p-n*.045f,dark);
            }
            for(int i=sparks.Count-1;i>=0;i--){
                var s=sparks[i];s.Age+=dt;if(s.Age>=.32f){sparks.RemoveAt(i);continue;}sparks[i]=s;
                var p=s.Origin+s.Velocity*s.Age;var n=Vector2.Perpendicular(s.Velocity).normalized*.037f;
                Tri(p+n,p+s.Velocity*.12f,p-n,new Color32(255,249,220,255));
            }
            mesh.Clear();mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetTriangles(tris,0);mesh.RecalculateBounds();
        }
    }
}
