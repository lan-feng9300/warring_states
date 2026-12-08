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
        const float HeroWindup=.15f, HeroDuration=1.2f;

        RectTransform heroStage;

        ChargePortrait heroPortrait;
        Rect portraitSlot;
        Text heroName,heroTarget,heroLine;

        float heroAge;
        int lastHeroTick=-1000;


        static void Frame(RectTransform rect,float left,float bottom,float right,float top){
            rect.anchorMin=new Vector2(left,bottom);rect.anchorMax=new Vector2(right,top);
            rect.offsetMin=rect.offsetMax=Vector2.zero;
        }
        static Texture2D Portrait(string key,string commander,out Rect slot){
            slot=new Rect(0,0,1,1);
            if(!string.IsNullOrEmpty(key)){
                var parts=key.Split('/');var data=Resources.Load<TextAsset>("FieldArt/portrait-slots");
                if(parts.Length==2 && data!=null && JObject.Parse(data.text)[parts[0]]?[parts[1]] is JToken token){
                    int n=(int)token;slot=new Rect(n%6/6f+.003f,1-(n/6+1)/5f+.003f,1f/6-.006f,1f/5-.006f);
                    return Resources.Load<Texture2D>("FieldArt/court-"+parts[1]);
                }
            }
            return commander=="韩昭"?Resources.Load<Texture2D>("FieldArt/han-zhao"):null;
        }
        void StartHero(WarBand source,WarBand victim,string result){
            heroAge=0;heroSource=source;heroVictim=victim;
            bool own=source.Squad.Side==WarringStates.BattleCore.BattleSide.Player;
            var force=own?CampaignMatch.Current?.Player:CampaignMatch.Current?.Enemy;
            string commander=own?input.Player.CommanderId:input.Enemy.CommanderId;
            heroStage=Panel("破阵特写",canvas,0,0,0,0,C("121917"));
            Frame(heroStage,.015f,.17f,.31f,.60f);heroStage.GetComponent<Image>().enabled=false;
            var gate=Place("主将横幅",heroStage,0,0,0,0);Frame(gate,0,0,1,1);
            var banner=gate.gameObject.AddComponent<ChargePanorama>();banner.texture=Resources.Load<Texture2D>("FieldArt/banner");
            banner.color=new Color(.64f,.42f,.25f,.88f);banner.raycastTarget=false;
            heroPortrait=null;portraitSlot=new Rect(0,0,1,1);
            var face=Portrait(force?.GeneralKey,commander,out portraitSlot);
            if(face!=null){
                var image=Place("主将近景",gate,0,0,10,10);
                image.anchorMin=new Vector2(0,0);image.anchorMax=new Vector2(0,1);image.pivot=new Vector2(0,.5f);
                image.anchoredPosition=Vector2.zero;image.sizeDelta=new Vector2(canvas.rect.height*.38f,0);
                heroPortrait=image.gameObject.AddComponent<ChargePortrait>();heroPortrait.texture=face;heroPortrait.raycastTarget=false;
            }
            heroName=Label(gate,commander,0,0,0,0,45,C("ffedc9"),true);
            Frame(heroName.rectTransform,.55f,.53f,.99f,.92f);
            heroTarget=Label(gate,result,0,0,0,0,32,C("ffd37f"),true);
            Frame(heroTarget.rectTransform,.50f,.23f,.99f,.55f);
            heroLine=Label(gate,FormationName(victim.Squad.Id),0,0,0,0,18,C("fff2cb"));
            Frame(heroLine.rectTransform,.50f,.05f,1,.25f);
            if(whinny.clip!=null)whinny.Play();
            DrawHero(0);
        }
        void DrawHero(float delta){
            heroAge+=delta;
            if(heroAge>=HeroDuration){FinishHero();return;}
            var t=Mathf.Clamp01(heroAge/.15f);
            heroStage.localRotation=Quaternion.Euler(0,0,Mathf.Lerp(-7,-2,t));
            heroStage.anchoredPosition=new Vector2(Mathf.Lerp(-180,0,t),0);
            if(heroPortrait!=null)heroPortrait.uvRect=portraitSlot;
        }
        void FinishHero(){
            if(heroStage==null)return;
            whinny.Stop();heroStage.gameObject.SetActive(false);Destroy(heroStage.gameObject);heroStage=null;
            breakTime=-100;
            if(sim.Complete && !replaying)ShowResult();
        }
    }
}
