using System;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Hexi
{
    // Fade only the exposed edge of the portrait, including when the face comes from an atlas.
    internal sealed class ChargePortrait : RawImage
    {
        protected override void OnPopulateMesh(VertexHelper vh){
            vh.Clear();var rect=rectTransform.rect;
            for(int i=0;i<=24;i++){
                float u=i/24f;Color tint=color;
                tint.a*=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.53f,1,u));
                float x=Mathf.Lerp(rect.xMin,rect.xMax,u),s=uvRect.x+u*uvRect.width;
                vh.AddVert(new Vector2(x,rect.yMin),tint,new Vector2(s,uvRect.yMin));
                vh.AddVert(new Vector2(x,rect.yMax),tint,new Vector2(s,uvRect.yMax));
                if(i==0)continue;
                int n=2*i;vh.AddTriangle(n-2,n-1,n+1);vh.AddTriangle(n-2,n+1,n);
            }
        }
    }

    public sealed partial class Theatre
    {
        const float HeroWindup=1.35f, HeroDuration=5.75f;
        internal const float HeroContact=2.79f;
        RectTransform heroStage;
        ChargePanorama panorama;
        ChargePortrait heroPortrait;
        Rect portraitSlot;
        Text heroName,heroTarget,heroLine;
        string heroOutcome;
        float heroAge;
        int lastHeroTick=-1000;
        AudioClip chargeScore;
        AudioSource chargeAudio;

        static void Frame(RectTransform rect,float left,float bottom,float right,float top){
            rect.anchorMin=new Vector2(left,bottom);rect.anchorMax=new Vector2(right,top);
            rect.offsetMin=rect.offsetMax=Vector2.zero;
        }
        void StartHero(WarBand source,WarBand victim,string result){
            heroAge=0;heroOutcome=result;
            heroStage=Panel("破阵特写",canvas,0,0,0,0,C("121917"));
            Frame(heroStage,0,0,1,1);heroStage.GetComponent<Image>().raycastTarget=true;
            var gate=Place("战场镜头",heroStage,0,0,0,0);
            Frame(gate,0,.145f,1,.855f);gate.gameObject.AddComponent<RectMask2D>();
            panorama=gate.gameObject.AddComponent<ChargePanorama>();panorama.raycastTarget=false;
            panorama.Routed=victim.Squad.Routed;panorama.EnemyUnit=victim.Squad.Unit;

            heroPortrait=null;portraitSlot=new Rect(0,0,1,1);
            Texture2D face=null;string key=CampaignMatch.Current?.Player.GeneralKey;
            if(!string.IsNullOrEmpty(key)){
                var parts=key.Split('/');var slots=Resources.Load<TextAsset>("FieldArt/portrait-slots");
                if(parts.Length==2 && slots!=null){
                    var slot=(int?)JObject.Parse(slots.text)[parts[0]]?[parts[1]];
                    if(slot.HasValue){
                        face=Resources.Load<Texture2D>("FieldArt/court-"+parts[1]);
                        portraitSlot=new Rect(slot.Value%6/6f+.003f,1-(slot.Value/6+1)/5f+.003f,1f/6-.006f,1f/5-.006f);
                    }
                }
            }else if(input.Player.CommanderId=="韩昭")face=Resources.Load<Texture2D>("FieldArt/han-zhao");
            if(face!=null){
                var image=Place("主将近景",gate,0,0,10,10);
                image.anchorMin=new Vector2(0,0);image.anchorMax=new Vector2(0,1);image.pivot=new Vector2(0,.5f);
                image.anchoredPosition=Vector2.zero;image.sizeDelta=new Vector2(canvas.rect.height*.79f,0);
                heroPortrait=image.gameObject.AddComponent<ChargePortrait>();heroPortrait.texture=face;heroPortrait.raycastTarget=false;
            }
            heroName=Label(gate,input.Player.CommanderId,0,0,0,0,64,C("ffedc9"),true);
            Frame(heroName.rectTransform,.51f,.40f,.86f,.64f);
            heroTarget=Label(gate,FormationName(source.Squad.Id)+"　／　"+FormationName(victim.Squad.Id),0,0,0,0,23,C("f5dcab"));
            Frame(heroTarget.rectTransform,.515f,.28f,.96f,.42f);
            Label(heroStage,PlaceName,30,12,460,54,23,C("d3bd8c"),true);
            var skip=Button(heroStage,"略过",0,15,92,40,FinishHero);
            var sr=(RectTransform)skip.transform.parent;sr.anchorMin=sr.anchorMax=new Vector2(1,1);sr.anchoredPosition=new Vector2(-116,-15);
            heroLine=Label(heroStage,"",0,0,0,0,24,C("e9d7ae"),true,TextAnchor.MiddleCenter);
            Frame(heroLine.rectTransform,.04f,.012f,.96f,.13f);
            if(chargeAudio==null){
                chargeAudio=gameObject.AddComponent<AudioSource>();chargeAudio.playOnAwake=false;
                chargeScore=MakeChargeScore();chargeAudio.clip=chargeScore;
            }
            chargeAudio.Play();DrawHero(0);
        }

        // Hoof pairs get closer together, followed by a short silence, a single impact and its decay.
        static AudioClip MakeChargeScore(){
            const int rate=22050;
            var pcm=new float[Mathf.CeilToInt(HeroDuration*rate)];var noise=new System.Random(41);
            void Beat(float at,float length,float hz,float loud,float grain){
                int start=(int)(at*rate),count=Math.Min((int)(length*rate),pcm.Length-start);
                for(int i=0;i<count;i++){
                    float t=(float)i/rate;
                    pcm[start+i]+=loud*(Mathf.Exp(-4*t/length)*Mathf.Sin(2*Mathf.PI*hz*t+1.7f*(1-Mathf.Exp(-20*t)))+
                        grain*(float)(noise.NextDouble()*2-1)*Mathf.Exp(-42*t));
                }
            }
            Beat(.09f,.84f,48,.35f,.06f);
            foreach(float at in new[]{.67f,1.34f,1.70f,2.0f,2.26f,2.47f}){
                Beat(at,.17f,84,.25f,.34f);Beat(at+.085f,.13f,106,.13f,.44f);
            }
            Beat(HeroContact,.72f,58,.62f,.48f);Beat(HeroContact+.025f,.31f,1220,.09f,.15f);
            Beat(3.03f,.30f,95,.21f,.50f);Beat(3.37f,.20f,79,.13f,.3f);Beat(4.04f,.82f,46,.18f,.05f);
            float wind=0;
            for(int i=0;i<pcm.Length;i++){
                float t=(float)i/rate;wind=.966f*wind+.034f*(float)(noise.NextDouble()*2-1);
                pcm[i]=Mathf.Clamp(pcm[i]+wind*(.16f+.28f*Mathf.Exp(-3*Mathf.Abs(t-2.53f)))*Mathf.Clamp01((HeroDuration-t)*3),-1,1);
            }
            var clip=AudioClip.Create("林口马蹄与战鼓",pcm.Length,1,rate,false);clip.SetData(pcm,0);return clip;
        }
        void DrawHero(float delta){
            heroAge+=delta;
            if(heroAge>=HeroDuration){FinishHero();return;}
            bool freeze=paused && !replaying;
            if(freeze && chargeAudio.isPlaying)chargeAudio.Pause();
            if(!freeze && !chargeAudio.isPlaying)chargeAudio.UnPause();
            panorama.Age=heroAge;panorama.SetVerticesDirty();
            bool close=heroAge<HeroWindup;
            heroName.enabled=heroTarget.enabled=close;
            if(heroPortrait!=null){
                heroPortrait.enabled=close;
                if(close){
                    float z=Mathf.Lerp(.83f,.71f,Mathf.SmoothStep(0,1,heroAge/HeroWindup));
                    var uv=portraitSlot;
                    heroPortrait.uvRect=new Rect(uv.x+.51f*(1-z)*uv.width,uv.y+.66f*(1-z)*uv.height,z*uv.width,z*uv.height);
                }
            }
            heroLine.text=heroAge>=4.38f?heroOutcome:"";
        }
        void FinishHero(){
            if(heroStage==null)return;
            chargeAudio.Stop();heroStage.gameObject.SetActive(false);Destroy(heroStage.gameObject);heroStage=null;
            breakTime=-100;
            if(sim.Complete && !replaying)ShowResult();
        }
    }
}
