using System.Collections.Generic;
using UnityEngine;
using WarringStates.BattleCore;
using WarringStates.BattleCore.FieldBattle;

namespace Hexi
{
    internal sealed class WarBand
    {
        public readonly FieldSquad Squad;
        public readonly GameObject Root;
        public Vector2 Position,From,Destination;
        public float Footprint;
        readonly SpriteRenderer[] bodies;
        readonly Vector2[] stations;
        readonly Sprite[] poses;
        readonly SpriteRenderer banner;
        readonly Transform health,morale;
        readonly SpriteRenderer shadow;
        readonly ParticleSystem dust;
        readonly bool red,horse;
        readonly int dir;
        float clock,brace,dustTime;
        public float LastDust { get; private set; } = -10;
        public WarBand(FieldSquad s,Transform scene,Sprite[] frames,Sprite flag,Sprite blur,Sprite pixel,Material mist)
        {
            Squad=s;red=s.Side==BattleSide.Enemy;dir=red?-1:1;horse=s.Unit==UnitType.Cavalry;poses=frames;
            Root=new GameObject(s.Id+" "+s.Unit);Root.transform.SetParent(scene);Root.transform.position=Position=From=Destination=Theatre.FieldPoint((float)s.X,(float)s.Y);
            shadow=Part("阵影",blur,Vector2.zero,0);
            shadow.color=new Color(.18f,.14f,.08f,.38f);shadow.transform.localScale=new Vector3(horse?2.7f:2.4f,2.1f,1);
            var offsets=new List<Vector2>();int ranks=horse?7:s.Unit==UnitType.Archer?5:6;
            for(int r=0;r<ranks;r++){
                int files=horse?3+2*(3-Mathf.Abs(3-r)):s.Unit==UnitType.Archer?8:13;
                for(int f=0;f<files;f++){
                    float depth=(r-(ranks-1)*.5f)*(horse?.63f:s.Unit==UnitType.Archer?.56f:.35f);
                    float side=(f-(files-1)*.5f)*(horse?.61f:s.Unit==UnitType.Archer?.84f:.52f);
                    offsets.Add(Theatre.GroundOffset(depth*dir,side));
                }
            }
            Footprint=horse?2.45f:1.70f;
            stations=offsets.ToArray();bodies=new SpriteRenderer[stations.Length];
            for(int i=0;i<bodies.Length;i++){
                var foot=Part("行伍投影",blur,stations[i]+new Vector2(-.22f,-.02f),-3600);
                foot.transform.localScale=new Vector3(horse?1.05f:.54f,.19f,1);foot.color=new Color(.18f,.16f,.11f,.48f);
                bodies[i]=Part("行伍",poses[0],stations[i],0);bodies[i].flipX=red;
                bodies[i].transform.localScale=Vector3.one*(horse?.91f:.83f);
            }
            banner=Part("军帜",flag,new Vector2(-dir*.76f,.15f),20);banner.flipX=red;
            health=Bar("兵力",pixel,2.28f,3.78f,Cutout.Ink(red?"c16a52":"72ada0"));
            morale=Bar("士气",pixel,2.28f,3.57f,Cutout.Ink("e0b960"));
            if(horse){
                var go=new GameObject("马蹄扬尘");go.transform.SetParent(scene);dust=go.AddComponent<ParticleSystem>();
                var main=dust.main;main.startLifetime=1.85f;main.startSpeed=0;main.startSize=1;
                main.maxParticles=500;main.simulationSpace=ParticleSystemSimulationSpace.World;
                var e=dust.emission;e.enabled=false;var sh=dust.shape;sh.enabled=false;
                var col=dust.colorOverLifetime;col.enabled=true;var g=new Gradient();
                g.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(.12f,0),new GradientAlphaKey(.55f,.18f),new GradientAlphaKey(0,1)});col.color=g;
                var sz=dust.sizeOverLifetime;sz.enabled=true;sz.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.52f,1,2.1f));
                var renderer=dust.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=mist;renderer.sortingOrder=-3500;dust.Play();
            }
        }
        SpriteRenderer Part(string name,Sprite sprite,Vector2 pos,int order){var g=new GameObject(name);g.transform.SetParent(Root.transform,false);g.transform.localPosition=pos;var r=g.AddComponent<SpriteRenderer>();r.sprite=sprite;r.sortingOrder=order;return r;}
        Transform Bar(string name,Sprite pixel,float w,float y,Color c){
            var track=Part(name,pixel,new Vector2(0,y),4300);track.color=Cutout.Ink("393d32");track.transform.localScale=new Vector3(w+.11f,.19f,1);
            var fill=Part(name+"实值",pixel,new Vector2(0,y),4301);fill.color=c;fill.transform.localScale=new Vector3(w,.12f,1);return fill.transform;
        }
        public void Brace(){brace=.8f;}
        public void Animate(float t,float dt,float visualTime,bool battle){
            bool show=Squad.Soldiers>0 && Squad.Flight==FlightFate.None && !Squad.Reserve;
            Root.SetActive(show);if(!show)return;
            Position=Vector2.Lerp(From,Destination,t);Root.transform.position=Position;
            bool march=battle && Squad.Moving;clock+=dt*(horse?11:7);brace=Mathf.Max(0,brace-dt);
            float alpha=Squad.Concealed?.38f:Squad.Routed?.65f:1;
            int active=Mathf.CeilToInt(bodies.Length*Mathf.Sqrt(Squad.Soldiers/(float)Squad.Initial));
            for(int i=0;i<bodies.Length;i++){
                var r=bodies[i];r.enabled=i<active;if(!r.enabled)continue;
                float phase=clock+i%5*.41f;int frame=march && Mathf.Sin(phase)>0?1:0;
                if(Squad.Unit==UnitType.Spear && (Squad.Bracing||brace>0))frame=2;
                r.sprite=poses[frame];float step=march?Mathf.Sin(phase)*(horse?.10f:.042f):0;
                r.transform.localPosition=stations[i]+new Vector2(step*dir*.4f,Mathf.Abs(step));
                float tint=.84f+.16f*((i*17)%11)/10;r.color=new Color(tint,tint,tint,alpha);
                r.sortingOrder=1000-Mathf.RoundToInt((Position.y+stations[i].y)*70);
            }
            banner.sortingOrder=1060-Mathf.RoundToInt(Position.y*70);banner.transform.localRotation=Quaternion.Euler(0,0,dir*(2+2*Mathf.Sin(clock*.45f)));
            banner.color=new Color(1,1,1,alpha);shadow.sortingOrder=-3800;
            health.localScale=new Vector3(2.28f*Squad.Soldiers/Squad.Initial,.12f,1);morale.localScale=new Vector3(2.28f*(float)Squad.Morale/100,.12f,1);
            if(horse && march && dt>0){dustTime+=dt;
                while(dustTime>=.045f){dustTime-=.045f;
                    for(int k=0;k<7;k++){var p=new ParticleSystem.EmitParams();
                        p.position=Position+new Vector2(-dir*Random.Range(1.0f,3.5f),Random.Range(-1.35f,1.3f));
                        p.velocity=new Vector2(-dir*Random.Range(1.65f,3.9f),Random.Range(.24f,.95f));p.startSize=Random.Range(.8f,1.8f);
                        p.startColor=new Color(.97f,.945f,.87f,Random.Range(.26f,.58f));dust.Emit(p,1);}
                    LastDust=visualTime;
                }
            }
        }
        public void PauseDust(bool pause){if(dust==null)return;if(pause)dust.Pause();else dust.Play();}
    }
}
