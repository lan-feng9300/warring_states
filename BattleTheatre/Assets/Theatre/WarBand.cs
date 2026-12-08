using System.Collections.Generic;
using UnityEngine;
using WarringStates.BattleCore;
using WarringStates.BattleCore.FieldBattle;

namespace Hexi
{
    internal sealed class WarBand
    {
        public FieldSquad Squad {get; private set;}
        int? previewFacing,previewSoldiers;
        public void Preview(int facing,int soldiers){previewFacing=facing;previewSoldiers=soldiers;}
        public void Bind(FieldSquad squad){
            previewFacing=null;previewSoldiers=null;
            Squad=squad;
            Position=From=Destination=Theatre.FieldPoint((float)squad.X,(float)squad.Y);
            Root.transform.position=Position;
            brace=recoil=clock=dustTime=routAge=exitAge=breakAge=contactBeat=0;impactActive=false;contact=Vector2.zero;
            standingTroops=squad.Soldiers;System.Array.Clear(stagger,0,stagger.Length);
            if(dust!=null)dust.Clear();
        }
        public readonly GameObject Root;
        public Vector2 Position,From,Destination;
        public float Footprint;
        readonly SpriteRenderer[] bodies,feet;
        SpriteRenderer engineView;float recoil;
        readonly Vector2[] stations;
        int[] slots,priority;
        float[] stagger;
        int standingTroops;
        void SetRanks(int capacity){
            slots=new int[capacity];priority=new int[bodies.Length];stagger=new float[bodies.Length];
            for(int i=0;i<priority.Length;i++)priority[i]=capacity;
            int seed=31;foreach(char c in Squad.Id)seed=unchecked(seed*31+c);
            var order=new System.Random(seed);
            for(int i=0;i<capacity;i++){
                int other=order.Next(i+1);slots[i]=slots[other];slots[other]=i;
            }
            for(int i=0;i<capacity;i++)priority[slots[i]]=i;
            standingTroops=Squad.Soldiers;
        }
        int ModelCount(int troops)=>troops<=0?0:Mathf.Clamp((int)((long)slots.Length*troops/Squad.Initial),1,slots.Length);
        public void TakeLoss(FieldImpact hit,Vector2 origin,FieldCasualties fallen){
            int before=ModelCount(standingTroops);
            standingTroops=Mathf.Max(0,standingTroops-hit.Lost);
            int after=ModelCount(standingTroops);
            float nearest=float.PositiveInfinity;int recoilSlot=-1;
            var rotation=Quaternion.Euler(0,0,Squad.FacingOctant*45);
            for(int n=0;n<before;n++){
                int i=slots[n];Vector2 foot=Position+(Vector2)(rotation*stations[i]);
                if(n>=after){
                    fallen.Fall(bodies[i],foot,foot-origin,hit.Kind,red,i);
                    bodies[i].enabled=feet[i].enabled=false;
                }else{
                    float distance=(foot-origin).sqrMagnitude;
                    if(distance<nearest){nearest=distance;recoilSlot=i;}
                }
            }
            if(recoilSlot>=0){
                stagger[recoilSlot]=.48f;
                if(hit.Kind==ImpactKind.Arrow)for(int j=0;j<Mathf.Min(after,1+hit.Lost/3);j++)
                    stagger[slots[(recoilSlot+7*j)%after]]=.32f+(j%3)*.05f;
            }
        }
        SpriteRenderer bannerEdge;
        public void MarkCommander(){
            banner.transform.localScale=Vector3.one*1.6f;
            var gold=bannerEdge=Part("金边帅旗",banner.sprite,banner.transform.localPosition,4500);
            gold.sortingOrder=banner.sortingOrder-1;gold.flipX=red;gold.transform.localScale=Vector3.one*1.68f;gold.color=Cutout.Ink("e5bc67");
            var leader=Part("阵前主将",poses[1],new Vector2(dir*1.6f,-.55f),4510);
            leader.flipX=red;leader.transform.localScale=Vector3.one*1.6f;
        }
        public Sprite ChargeSprite=>poses[1];
        public Sprite StandardSprite=>banner.sprite;
        public Sprite ShadowSprite=>shadow.sprite;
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
                    float depth=(r-(ranks-1)*.5f)*(horse?.31f:s.Unit==UnitType.Archer?.46f:.35f);
                    float side=(f-(files-1)*.5f)*(horse?.42f:s.Unit==UnitType.Archer?.58f:.35f);
                    offsets.Add(Theatre.GroundOffset(depth*dir,side));
                }
            }
            Footprint=horse?2.45f:1.70f;
            stations=offsets.ToArray();bodies=new SpriteRenderer[stations.Length];feet=new SpriteRenderer[stations.Length];
            for(int i=0;i<bodies.Length;i++){
                var foot=feet[i]=Part("行伍投影",blur,stations[i]+new Vector2(-.22f,-.02f),-3600);
                foot.transform.localScale=new Vector3(horse?1.05f:.54f,.19f,1);foot.color=new Color(.18f,.16f,.11f,.48f);
                bodies[i]=Part("行伍",poses[0],stations[i],0);bodies[i].flipX=red;
                bodies[i].transform.localScale=Vector3.one*(horse?.91f:.83f);
            }
            SetRanks(bodies.Length);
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
        public void EquipBattery(Sprite engine){
            SetRanks(8);
            engineView=Part("投石车",engine,new Vector2(dir*.7f,-.45f),2350);
            engineView.flipX=red;engineView.transform.localScale=Vector3.one*1.24f;
            for(int i=0;i<Mathf.Min(8,stations.Length);i++)
                stations[i]=new Vector2((i%4-1.5f)*.76f,(i/4-.5f)*1.14f);
        }
        Vector2 contact;
        float contactBeat,routAge,exitAge,breakAge;
        bool impactActive;
        readonly Color steadyMorale=Cutout.Ink("e0b960");
        float sparkBeat;
        public bool SparkAtContact(float dt,out Vector2 spot){
            spot=Position+contact*.85f+Vector2.up*.65f;
            if(contact==Vector2.zero || !Squad.Active || Squad.Side!=BattleSide.Player){sparkBeat=0;return false;}
            sparkBeat+=dt;if(sparkBeat<.23f)return false;sparkBeat%=.23f;return true;
        }
        public void SetContact(Vector2 toward){contact=toward.normalized;}
        public void BreakRanks(){breakAge=0;impactActive=true;}
        public void LaunchStone(){recoil=.35f;}
        public void Brace(){brace=.8f;}
        public void Animate(float t,float dt,float visualTime,bool battle){
            int soldiers=previewSoldiers??standingTroops;int facing=previewFacing??Squad.FacingOctant;
            bool leaving=Squad.Flight!=FlightFate.None;
            exitAge=leaving?exitAge+dt:0;
            bool fleeing=Squad.Routed || Squad.Flight==FlightFate.Escaped;
            bool show=soldiers>0 && (!leaving || exitAge<.7f) && !Squad.Reserve;
            Root.SetActive(show);if(!show)return;
            Position=Vector2.Lerp(From,Destination,t);Root.transform.position=Position;
            if(fleeing)routAge+=dt;else routAge=0;
            float loose=Mathf.SmoothStep(0,1,Mathf.Clamp01(routAge/.8f));
            bool march=battle && (Squad.Moving || fleeing);bool sprint=march && Squad.DirectedCharge;
            Vector2 heading=(Destination-From).normalized;
            clock+=dt*(sprint?19:horse?11:7);brace=Mathf.Max(0,brace-dt);
            float alpha=(Squad.Concealed && !Squad.ForestSortie?.23f:1)*Mathf.Clamp01(1-exitAge/.7f);
            float beat=Mathf.Repeat(visualTime*2.45f,.999f);
            contactBeat=contact.sqrMagnitude>0 && !fleeing ? Mathf.Sin(beat*Mathf.PI*2)*.24f:0;
            if(impactActive){breakAge+=dt;if(breakAge>=1.45f)impactActive=false;}
            float blast=impactActive?Mathf.Clamp01(breakAge/.40f):0;
            float settle=impactActive?1-Mathf.SmoothStep(0,1,Mathf.Clamp01((breakAge-.42f)/1.03f)):0;
            int active=ModelCount(soldiers);
            for(int i=0;i<bodies.Length;i++){
                var r=bodies[i];r.enabled=feet[i].enabled=priority[i]<active;if(!r.enabled)continue;
                float phase=clock+i%5*.41f;int frame=march && Mathf.Sin(phase)>0?1:0;
                if(Squad.Unit==UnitType.Spear && (Squad.Bracing||brace>0))frame=2;
                stagger[i]=Mathf.Max(0,stagger[i]-dt);float flinch=Mathf.Sin(Mathf.PI*stagger[i]/.48f);
                r.transform.localRotation=Quaternion.Euler(0,0,dir*flinch*25+(sprint?-heading.x*12:0));
                r.transform.localScale=new Vector3(1,1-.32f*flinch,1)*(horse?.91f:.83f);
                r.sprite=poses[frame];float step=march?Mathf.Sin(phase)*(sprint?.23f:horse?.10f:.042f):0;
                var station=(Vector2)(Quaternion.Euler(0,0,facing*45)*stations[i]);
                if(sprint)station+=heading*.42f*Vector2.Dot(station,heading);
                float angle=i*2.39996f;var radial=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle)*.68f);
                station+=contact*contactBeat+loose*(radial*(.8f+i%4*.4f)+new Vector2(-dir*(i%5)*.27f,0));
                float displacement=blast*settle*(1.3f+i%6*.39f);
                station+=radial*displacement;
                float lift=impactActive?Mathf.Sin(blast*Mathf.PI)*(.28f+i%5*.18f):0;
                r.transform.localRotation*=Quaternion.Euler(0,0,(i%2==0?1:-1)*displacement*15+loose*Mathf.Sin(phase)*10);
                r.transform.localPosition=Vector2.up*lift+station+new Vector2(step*dir*.4f,Mathf.Abs(step));
                feet[i].transform.localPosition=station+new Vector2(-.22f,-.02f);
                r.flipX=fleeing && routAge>.13f?!red:sprint && Mathf.Abs(heading.x)>.15f?heading.x<0:red ^ (facing>=3 && facing<=5);
                feet[i].color=new Color(.18f,.16f,.11f,.48f*alpha);
                float tint=.84f+.16f*((i*17)%11)/10;r.color=new Color(tint,tint,tint,alpha);
                r.sortingOrder=1000-Mathf.RoundToInt((Position.y+station.y)*70);
            }
            if(engineView!=null){
                recoil=Mathf.Max(0,recoil-dt);
                engineView.transform.localRotation=Quaternion.Euler(0,0,-dir*recoil*21);
            }
            banner.sortingOrder=1060-Mathf.RoundToInt(Position.y*70);banner.transform.localRotation=Quaternion.Euler(0,0,dir*(2+2*Mathf.Sin(clock*.45f)));
            if(bannerEdge!=null){bannerEdge.sortingOrder=banner.sortingOrder-1;bannerEdge.transform.localRotation=banner.transform.localRotation;}
            banner.color=new Color(1,1,1,alpha);shadow.sortingOrder=-3800;
            health.localScale=new Vector3(2.28f*soldiers/Squad.Initial,.12f,1);morale.localScale=new Vector3(2.28f*(float)Squad.Morale/100,.12f,1);
            morale.GetComponent<SpriteRenderer>().color=fleeing?Color.gray:steadyMorale;
            if(dust!=null && Time.unscaledDeltaTime>0){var main=dust.main;main.simulationSpeed=Mathf.Max(.01f,dt/Time.unscaledDeltaTime);}
            if(horse && march && (!Squad.Concealed || Squad.ForestSortie) && dt>0){dustTime+=dt;
                while(dustTime>=.045f){dustTime-=.045f;
                    for(int k=0;k<(sprint?12:6);k++){var p=new ParticleSystem.EmitParams();
                        p.position=Position-heading*Random.Range(.9f,sprint?4.4f:2.6f)+Vector2.Perpendicular(heading)*Random.Range(-1.05f,1.05f);
                        p.velocity=-heading*Random.Range(1.65f,sprint?5.5f:3.2f)+Vector2.up*Random.Range(.24f,.95f);p.startSize=Random.Range(.8f,1.8f);
                        p.startColor=new Color(.97f,.945f,.87f,Random.Range(.26f,.58f));dust.Emit(p,1);}
                    LastDust=visualTime;
                }
            }
        }
        public void PauseDust(bool pause){if(dust==null)return;if(pause)dust.Pause();else dust.Play();}
    }
}
