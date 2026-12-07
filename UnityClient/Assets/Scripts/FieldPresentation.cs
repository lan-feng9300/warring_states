using System;
using System.Collections;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class CampaignBoard
{
    readonly Dictionary<string,Texture> art=new Dictionary<string,Texture>();
    RectTransform flag;
    Vector2 flagPoint;
    bool flagValid;
    string flagArmy;
    bool unroll;
    void Inspect(string id){selected=id;panelOpen=true;cityPreview=world.Cities[id].Owner==player;Draw();}
    IEnumerator Unroll(RectTransform root){
        var fade=root.gameObject.AddComponent<CanvasGroup>();
        for(float t=0;root && t<.19f;t+=Time.unscaledDeltaTime){
            var n=Mathf.SmoothStep(0,1,t/.19f);root.anchoredPosition=new Vector2((1-n)*20,0);
            fade.alpha=.65f+.35f*n;yield return null;
        }
        if(root){root.anchoredPosition=Vector2.zero;fade.alpha=1;}
    }
    void FinishScroll(int first){
        if(!unroll)return;
        unroll=false;
        var group=Rect("展开情报",0,0,1440,810);
        while(page.GetChild(first)!=group) page.GetChild(first).SetParent(group,false);
        StartCoroutine(Unroll(group));
    }
    readonly Color cream=Rgb(250,231,191);
    RawImage Paint(string asset,float x,float y,float w,float h, Transform parent=null){
        if(!art.TryGetValue(asset,out var tex)) art[asset]=tex=Resources.Load<Texture2D>("FieldArt/"+asset);
        var image=Rect(asset,x,y,w,h,parent).gameObject.AddComponent<RawImage>();
        image.texture=tex;image.raycastTarget=false;return image;
    }
    RawImage CityPiece(string type,float x,float y,float width,float height){
        var piece=Paint("fortifications",x,y,width,height);
        piece.uvRect=new UnityEngine.Rect(type=="Pass"?.5f:0,.10f,.5f,.79f);
        return piece;
    }
    Button Control(string id,Graphic image,Action action,bool enabled){
        image.raycastTarget=true;
        var b=image.gameObject.AddComponent<Button>(); b.targetGraphic=image;
        var colors=b.colors;colors.normalColor=new Color(.95f,.92f,.86f);
        colors.highlightedColor=new Color(1,.98f,.73f);colors.pressedColor=new Color(.73f,.67f,.51f);
        colors.disabledColor=new Color(.60f,.58f,.56f);colors.fadeDuration=.10f;
        b.colors=colors;b.interactable=enabled;b.onClick.AddListener(()=>action());buttons[id]=b;return b;
    }
    void ResourceHUD(int i,string glyph,string title,decimal value){
        int x=815+i*198;
        var coin=Box(title,x,33,25,25,i==0?Gold:i==1?Rgb(186,153,73):Rgb(179,99,74));
        coin.pivot=new Vector2(.5f,.5f);coin.localRotation=Quaternion.Euler(0,0,45);
        Label(glyph,x-18,15,36,36,20,Field,true,TextAnchor.MiddleCenter);
        Label(title,x+25,5,130,24,16,Gold);
        Label(value.ToString("N0"),x+25,26,155,44,28,cream,true);
    }
    decimal[] Stocks(){var n=world.Nations[player];return new[]{n.Silver,n.Grain,(decimal)n.Stability};}
    IEnumerator Pulse(Text t,float seconds,float rise){
        var rt=t.rectTransform;var pos=rt.anchoredPosition;var c=t.color;
        for(float elapsed=0;elapsed<seconds;elapsed+=Time.unscaledDeltaTime){
            if(!t)yield break;float n=elapsed/seconds;
            rt.anchoredPosition=pos+Vector2.up*(rise*n);rt.localScale=Vector3.one*(1+.15f*Mathf.Sin(Mathf.PI*Mathf.Min(1,n*4)));
            t.color=new Color(c.r,c.g,c.b,Mathf.Min(1,(1-n)*4));yield return null;
        }
        if(t)Destroy(t.gameObject);
    }
    void Payout(decimal[] before){
        var now=Stocks();
        for(int i=0;i<before.Length;i++){
            decimal diff=now[i]-before[i];if(diff==0)continue;
            var t=Label(Delta(diff),920+i*198,40,95,35,19,diff>0?Rgb(143,239,151):Rgb(255,132,104),true);
            StartCoroutine(Pulse(t,1.55f,22));
        }
    }
    void ArmyFlag(Vector2 dest){
        var from=flagValid && flagArmy==army?flagPoint:dest;
        flagValid=true;flagArmy=army;flag=Rect("行军旗",0,0,1,1);
        Paint("banner",0,0,62,69,flag);
        var mark=Label(names[player],0,0,32,23,17,cream,true,TextAnchor.MiddleCenter);
        mark.transform.SetParent(flag,false);mark.rectTransform.anchoredPosition=new Vector2(9,-6);
        StartCoroutine(Glide(flag,from,dest));
    }
    IEnumerator Glide(RectTransform rt,Vector2 from,Vector2 to){
        for(float elapsed=0;rt && elapsed<.55f;elapsed+=Time.unscaledDeltaTime){
            if(rt!=flag)yield break;
            flagPoint=Vector2.Lerp(from,to,Mathf.SmoothStep(0,1,elapsed/.55f));
            rt.anchoredPosition=new Vector2(flagPoint.x+12,-flagPoint.y+64);yield return null;
        }
        if(rt && rt==flag){flagPoint=to;rt.anchoredPosition=new Vector2(to.x+12,-to.y+64);}
    }
    void Departure(){
        var shade=Paint("focus",24,138,920,570);
        var plate=Paint("lacquer",300,347,340,92);
        var t=Label("拔 营 出 征",300,347,340,88,42,cream,true,TextAnchor.MiddleCenter);
        StartCoroutine(Pulse(t,1.05f,5));Destroy(shade.gameObject,1.05f);Destroy(plate.gameObject,1.05f);
    }
    Dictionary<string,Dictionary<string,int>> portraitSlots;
    void CourtPortrait(string person,float x,float y,float size,string origin=null){
        Box("肖像金边",x-2,y-2,size+4,size+4,Gold);
        if(player=="Han" && person=="Premier"){Paint("han-zhao",x,y,size,size);return;}
        int slot=portraitSlots[origin??player][person];
        var portrait=Paint("court-"+person,x,y,size,size);
        const int columns=6, rows=5;
        const float inset=.003f;
        portrait.uvRect=new UnityEngine.Rect(slot%columns/(float)columns+inset,1-(slot/columns+1)/(float)rows+inset,
            1f/columns-2*inset,1f/rows-2*inset);
    }
    void CommanderCard(){
        var img=Paint("wood",1120,713,299,88);
        Control("openGenius",img,()=>{tab=3;insideCapital=false;ledgerOpen=false;talentFilter=0;talentPage=0;talentId="Premier";Draw();},true);
        CourtPortrait("Premier",1130,718,77);
        Label(world.Academy.Name,1216,718,186,34,25,cream,true);
        Label(new string('★',world.Academy.Stars),1216,751,179,20,17,Gold,true);
        Label(world.YouthCaptured?"被俘":world.OfficeHolder(player,"Premier")=="Premier"?"在任相国":"相国候选",1216,771,190,23,15,cream);
    }
}
