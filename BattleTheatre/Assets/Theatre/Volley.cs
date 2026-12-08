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
        readonly List<(Vector2 from,Vector2 to,float age)> waves=new List<(Vector2,Vector2,float)>();
        public void Panic(Vector2 from,Vector2 to)=>waves.Add((from,to,0));
        struct Boulder{public Vector2 A,B;public float Age,Flight;}
        struct Fragment{public Vector2 A,V;public float Age;}
        readonly List<Boulder> boulders=new List<Boulder>();
        readonly List<Fragment> fragments=new List<Fragment>();
        public void Scatter(Vector2 at){
            for(int i=0;i<45;i++){
                var radial=Circle(i,45)*Random.Range(2.6f,6.2f);
                fragments.Add(new Fragment{A=at+Random.insideUnitCircle*.85f,V=radial+Vector2.up*2.5f});
            }
        }
        public void Throw(Vector2 a,Vector2 b,int flight){boulders.Add(new Boulder{A=a,B=b,Flight=flight});}
        public void Clear(){waves.Clear();arrows.Clear();sparks.Clear();fragments.Clear();boulders.Clear();mesh.Clear();}
        public bool StoneVisible=>boulders.Exists(s=>s.Age<s.Flight);
        void SiegeEffects(float dt){
            for(int i=boulders.Count-1;i>=0;i--){
                var s=boulders[i];s.Age+=dt;boulders[i]=s;float t=s.Age/s.Flight;
                if(t<1){
                    var p=Vector2.Lerp(s.A,s.B,t)+Vector2.up*(6*4*t*(1-t));
                    for(int j=0;j<16;j++)Tri(p,p+Circle(j,16)*.42f,p+Circle(j+1,16)*.42f,new Color32(35,33,31,255));
                }else{
                    float after=s.Age-s.Flight;if(after>.55f){boulders.RemoveAt(i);continue;}
                    float radius=.35f+Mathf.Sqrt(after/.55f)*4.5f;var color=new Color32(245,208,143,(byte)(255*(1-after/.55f)));
                    for(int j=0;j<28;j++){var a=Circle(j,28);var b=Circle(j+1,28);a.y*=.58f;b.y*=.58f;
                        Tri(s.B+a*radius,s.B+b*radius,s.B+b*(radius+.27f),color);
                        Tri(s.B+a*radius,s.B+b*(radius+.27f),s.B+a*(radius+.27f),color);
                        Tri(s.B+a*radius*.78f,s.B+b*radius*.78f,s.B+b*radius*.82f,color);}
                }
            }
            for(int i=fragments.Count-1;i>=0;i--){
                var f=fragments[i];f.Age+=dt;if(f.Age>.8f){fragments.RemoveAt(i);continue;}fragments[i]=f;
                var p=f.A+f.V*f.Age+Vector2.down*6*f.Age*f.Age;
                var v=(Vector2)(Quaternion.Euler(0,0,260*f.Age)*Vector2.up)*.21f;var w=Vector2.Perpendicular(v)*.55f;
                var c=new Color32(96,63,43,245);Tri(p+v+w,p-v+w,p-v-w,c);Tri(p+v+w,p-v-w,p+v-w,c);
            }
        }
        static Vector2 Circle(int i,int n){float a=i*2*Mathf.PI/n;return new Vector2(Mathf.Cos(a),Mathf.Sin(a));}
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
        public const float ArrowImpactTime=.68f;
        public void Fire(Vector2 a,Vector2 b,bool highlight){
            int count=highlight?84:54;
            for(int i=0;i<count;i++){
                var stripe=Random.Range(-1.5f,1.5f);var offset=new Vector2(Random.Range(-1.1f,1.1f),stripe);
                arrows.Add(new Arrow{A=a+offset+Vector2.up*.95f,B=b+offset+Random.insideUnitCircle*.68f,
                    Age=-i/(float)count*.20f,Duration=Random.Range(ArrowImpactTime-.05f,ArrowImpactTime+.05f),Height=Random.Range(3.6f,5.8f)});
            }
        }
        void Tri(Vector2 a,Vector2 b,Vector2 c,Color32 tint){
            int i=vertices.Count;vertices.Add(a);vertices.Add(b);vertices.Add(c);colors.Add(tint);colors.Add(tint);colors.Add(tint);tris.Add(i);tris.Add(i+1);tris.Add(i+2);
        }
        void ChargeRoute(Vector2 from,Vector2 to,float time){
            var axis=to-from;float length=axis.magnitude;
            if(length<1)return;
            var forward=axis/length;var side=Vector2.Perpendicular(forward);
            var gold=new Color32(255,226,142,230);var edge=new Color32(100,61,31,210);
            for(float d=1.2f+Mathf.Repeat(time*3,1.7f);d<length-.6f;d+=1.7f){
                var tip=from+forward*d;var back=tip-forward*.65f;
                Tri(tip+forward*.08f,back+side*.30f,back-side*.30f,edge);
                Tri(tip,back+side*.20f,back-side*.20f,gold);
            }
            for(int j=0;j<32;j+=2){
                var a=Circle(j,32);var b=Circle(j+1,32);a.y*=.48f;b.y*=.48f;
                Tri(to+a*1.9f,to+b*1.9f,to+b*2.1f,gold);
                Tri(to+a*1.9f,to+b*2.1f,to+a*2.1f,gold);
            }
        }
        public void Animate(float dt,Dictionary<string,WarBand> bands,float time){
            Airborne=0;vertices.Clear();colors.Clear();tris.Clear();var dark=new Color32(34,35,30,255);
            for(int i=arrows.Count-1;i>=0;i--){
                var a=arrows[i];a.Age+=dt;if(a.Age>=a.Duration){
                    float embedded=a.Age-a.Duration;if(embedded>=1){arrows.RemoveAt(i);continue;}
                    arrows[i]=a;var shaft=(a.A-a.B+Vector2.up*(4*a.Height)).normalized;
                    var edge=Vector2.Perpendicular(shaft)*.035f;
                    Tri(a.B-edge,a.B+edge,a.B+shaft*.43f,new Color32(59,48,36,(byte)(220*Mathf.Clamp01((1-embedded)*4))));
                    continue;
                }arrows[i]=a;if(a.Age<0)continue;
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
            foreach(var band in bands.Values){
                var s=band.Squad;
                if(s.Side==WarringStates.BattleCore.BattleSide.Player && s.Active && s.DirectedCharge &&
                    s.TargetId!=null && bands.TryGetValue(s.TargetId,out var target))ChargeRoute(band.Position,target.Position,time);
            }
            for(int i=waves.Count-1;i>=0;i--){
                var w=waves[i];w.age+=dt;
                if(w.age>=1){waves.RemoveAt(i);continue;}
                waves[i]=w;var center=Vector2.Lerp(w.from,w.to,w.age);
                var tint=new Color32(195,45,38,(byte)(210*(1-w.age)));
                float radius=.4f+3*w.age;
                for(int j=0;j<32;j++){
                    var a=Circle(j,32);var b=Circle(j+1,32);
                    Tri(center+a*radius,center+b*radius,center+b*(radius+.18f),tint);
                    Tri(center+a*radius,center+b*(radius+.18f),center+a*(radius+.18f),tint);
                }
            }
            SiegeEffects(dt);
            mesh.Clear();mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetTriangles(tris,0);mesh.RecalculateBounds();
        }
    }
}
