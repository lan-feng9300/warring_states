using System;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using WarringStates.BattleCore;
using WarringStates.BattleCore.FieldBattle;

namespace Hexi
{
    public sealed partial class Theatre
    {
        RectTransform canvas;GameObject briefPanel,hud,focus;Text briefCount,composition,scout,ambush,briefDetail,clock,hanCount,weiCount,lastEvent,focusText,pauseText,zoomText,speedText;
        RectTransform lossLayer,chaseBar;
        readonly Text[] standardNames=new Text[2];
        Text friendlyCue, hostileCue;
        TacticalOpportunity friendlyWindow, hostileWindow;
        int cueTick = -1;
        bool showHighlights=true,keyMoments;
        int watchUntilTick;
        readonly System.Collections.Generic.HashSet<string> watchedOpenings=new System.Collections.Generic.HashSet<string>();
        void WatchOpening(TacticalOpportunity cue){
            if(cue==null || !keyMoments)return;
            var general=cue.Actor.Side==BattleSide.Player?CampaignMatch.Current?.Player:CampaignMatch.Current?.Enemy;
            if(cue.Actor.Unit!=UnitType.Cavalry && cue.Actor.Unit!=UnitType.Spear &&
                general?.Specialty!=(int)cue.Actor.Unit)return;
            string key=cue.Actor.Id+"/"+cue.Target.Id;
            if(watchedOpenings.Add(key))watchUntilTick=Math.Max(watchUntilTick,sim.Tick+cue.Remaining+1);
        }
        float PlaybackRate=>openingSlow>0?.35f:!keyMoments || selectedBand!=null || paused?CommandSpeed:
            sim.InPursuit || sim.Tick<watchUntilTick || focusUntil>visualTime?
            Mathf.Min(1,speed):Mathf.Max(2,speed);
        Text highlightSetting;
        Text stanceStatus;
        readonly Button[] stanceButtons=new Button[3];
        static readonly string[] stanceNames={"稳守","强攻","包抄","撤退"};
        readonly Text[] notices=new Text[8];Material spot;
        static Color C(string s)=>Cutout.Ink(s);
        RectTransform Place(string name,Transform parent,float x,float y,float w,float h){
            var g=new GameObject(name,typeof(RectTransform));var r=(RectTransform)g.transform;r.SetParent(parent,false);
            r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);return r;
        }
        RectTransform Panel(string n,Transform p,float x,float y,float w,float h,Color c){
            var r=Place(n,p,x,y,w,h);var im=r.gameObject.AddComponent<Image>();im.color=c;im.raycastTarget=false;return r;
        }
        Text Label(Transform p,string txt,float x,float y,float w,float h,int sz,Color c,bool title=false,TextAnchor align=TextAnchor.MiddleLeft){
            var r=Place(txt,p,x,y,w,h);var t=r.gameObject.AddComponent<Text>();t.font=title?serif:font;t.fontSize=sz;t.color=c;
            t.text=txt;t.alignment=align;t.raycastTarget=false;t.horizontalOverflow=HorizontalWrapMode.Wrap;t.verticalOverflow=VerticalWrapMode.Truncate;return t;
        }
        Text Button(Transform p,string txt,float x,float y,float w,float h,Action click,bool primary=false){
            var r=Panel(txt,p,x,y,w,h,C(primary?"9a4532":"3b443c"));var im=r.GetComponent<Image>();im.raycastTarget=true;
            var b=r.gameObject.AddComponent<Button>();b.targetGraphic=im;b.onClick.AddListener(()=>click());return Label(r,txt,0,0,w,h,18,C("f6e2ba"),false,TextAnchor.MiddleCenter);
        }
        void CreateUI(){
            var c=new GameObject("临阵军幕",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));canvas=c.GetComponent<RectTransform>();
            c.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;var sc=c.GetComponent<CanvasScaler>();sc.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;sc.referenceResolution=new Vector2(1440,900);sc.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            new GameObject("战场输入",typeof(EventSystem),typeof(StandaloneInputModule));
            var ink=C("252d29");var gold=C("d9b175");var paper=C("f3e4bf");var muted=C("c4c5aa");
            var h=Place("临战",canvas,0,0,1440,900);hud=h.gameObject;
            var top=Panel("战况",h,0,0,1440,78,ink);
            Panel("朱印",top,25,17,42,43,C("a44834"));Label(top,Friendly,25,14,42,46,28,paper,true,TextAnchor.MiddleCenter);
            Label(top,PlaceName,83,8,240,57,37,paper,true);Label(top,"野 战",255,26,95,31,17,gold);
            highlightSetting=Button(top,"高光特写 · 开",360,15,143,46,()=>{
                showHighlights=!showHighlights;
                highlightSetting.text=showHighlights?"高光特写 · 开":"高光特写 · 关";
            });
            keyMoments=CampaignMatch.Current!=null;
            Text pace=null;
            pace=Button(top,keyMoments?"关键时刻":"完整指挥",511,15,120,46,()=>{
                keyMoments=!keyMoments;pace.text=keyMoments?"关键时刻":"完整指挥";
                cueTick=-1;
            });
            clock=Label(top,"",640,13,244,49,25,paper,false,TextAnchor.MiddleCenter);
            Label(top,Hostile,1348,16,55,43,29,C("df8c68"),true,TextAnchor.MiddleCenter);
            Button(top,"敌军战况",939,14,165,50,ToggleIntel,true);
            weiCount=Label(top,"",1130,17,210,42,21,paper,false,TextAnchor.MiddleRight);
            Panel("细金边",top,0,76,1440,2,C("b49767"));
            var bottom=Panel("军令台",h,0,818,1440,82,ink);
            h.anchorMin=Vector2.zero;h.anchorMax=Vector2.one;h.offsetMin=h.offsetMax=Vector2.zero;
            bottom.anchorMin=bottom.anchorMax=new Vector2(0,0);bottom.anchoredPosition=new Vector2(0,82);
            void Across(RectTransform r){r.anchorMax=new Vector2(1,r.anchorMax.y);r.sizeDelta=new Vector2(0,r.sizeDelta.y);}
            Across(top);Across(bottom);
            top.GetComponent<Image>().raycastTarget=bottom.GetComponent<Image>().raycastTarget=true;
            BuildSelection(h);
            hanCount=Label(bottom,"",24,3,285,35,23,paper,true);
            lastEvent=Label(bottom,"盾列迎敌　·　弓手候令",24,37,294,42,17,gold);
            stanceStatus=Label(bottom,"",254,0,244,24,15,gold);
            for(int i=0;i<3;i++){
                var stance=(Stance)i;
                stanceButtons[i]=Button(bottom,stanceNames[i],254+i*64,29,61,42,
                    ()=>SubmitOrder(CommandType.SetStance,stance,null,null)).GetComponentInParent<Button>();
            }
            strikeButton=Button(bottom,"突击敌阵",460,12,150,58,()=>QuickOrder(CommandType.Charge),true);
            Button(bottom,"击鼓催阵",622,12,142,58,()=>QuickOrder(CommandType.Rally),true);
            Button(bottom,"声东击西",776,12,142,58,()=>QuickOrder(CommandType.Feint),true);
            Button(bottom,"增援",936,5,72,34,()=>{var unit=Own().FirstOrDefault(s=>s.Reserve);if(unit!=null)SubmitOrder(CommandType.DeployReserve,null,unit.Id,null);});
            Button(bottom,"伏骑",936,42,72,34,Maneuver);
            withdrawLabel=Button(bottom,"撤退",1016,5,98,34,()=>{
                if(sim.InPursuit){SubmitOrder(CommandType.EndPursuit,null,null,null);return;}
                if(withdrawLabel.text=="确认撤退")SubmitOrder(CommandType.SetStance,Stance.Withdraw,null,null);
                else withdrawLabel.text="确认撤退";
            });
            Button(bottom,"死战破阵",1016,42,98,34,()=>QuickOrder(CommandType.Breakthrough));
            pauseText=Button(bottom,"暂停",1130,20,84,45,TogglePause);
            speedText=Button(bottom,"1×",1221,20,84,45,()=>{keyMoments=false;pace.text="完整指挥";speed=speed==1?2:speed==2?.5f:1;});
            zoomText=Button(bottom,"近观",1312,20,100,45,()=>closeView=!closeView);
            edgeGlow=new Image[2];
            for(int i=0;i<2;i++){
                var edge=Panel("战机边光",h,0,0,6,0,Color.clear);
                edge.anchorMin=new Vector2(i,0);edge.anchorMax=new Vector2(i,1);edge.pivot=new Vector2(i,1);edgeGlow[i]=edge.GetComponent<Image>();
            }
            reticle=Button(h,"◎",0,0,108,82,()=>OpenTacticalCue(false));
            var lens=Place("瞄准纹",reticle.transform.parent,9,0,90,82).gameObject.AddComponent<RawImage>();
            lens.texture=Resources.Load<Texture2D>("FieldArt/focus");lens.color=new Color(1,.72f,.30f,.52f);lens.raycastTarget=false;
            reticle.fontSize=59;reticle.GetComponentInParent<Image>().color=Color.clear;
            friendlyCue=Button(h,"战机",28,87,515,40,()=>OpenTacticalCue(false));
            hostileCue=Button(h,"敌情",28,132,515,40,()=>OpenTacticalCue(true));
            friendlyCue.transform.parent.gameObject.SetActive(false);
            hostileCue.transform.parent.gameObject.SetActive(false);
            focus=Panel("战术聚光",h,0,0,1440,900,Color.white).gameObject;var fogRect=(RectTransform)focus.transform;fogRect.anchorMin=Vector2.zero;fogRect.anchorMax=Vector2.one;fogRect.offsetMin=fogRect.offsetMax=Vector2.zero;
            spot=new Material(Resources.Load<Shader>("BattleFocus"));focus.GetComponent<Image>().material=spot;
            focusText=Label(focus.transform,"",0,580,1440,112,67,gold,true,TextAnchor.MiddleCenter);focusText.fontStyle=FontStyle.Bold;
            var stroke=focusText.gameObject.AddComponent<Shadow>();stroke.effectColor=C("552c21");stroke.effectDistance=new Vector2(2,-3);
            focus.transform.SetSiblingIndex(1);
            chaseBar=Panel("脱逃时限",top,620,64,290,7,C("e4a14c"));
            for(int i=0;i<2;i++){
                var force=i==0?CampaignMatch.Current?.Player:CampaignMatch.Current?.Enemy;
                var army=i==0?input.Player:input.Enemy;
                var standard=Panel("帅旗名号",h,0,0,164,30,C(i==0?"285047":"763f31"));
                Panel("旗绣金边",standard,0,0,164,2,gold);
                standardNames[i]=Label(standard,(force?.Rank??"主将")+" "+army.CommanderId,1,0,162,30,18,paper,true,TextAnchor.MiddleCenter);
            }
            lossLayer=Place("阵前伤亡",canvas,0,0,0,0);
            for(int i=0;i<notices.Length;i++){
                var n=notices[i]=Label(lossLayer,"",0,0,155,38,22,C("8e2b22"),true,TextAnchor.MiddleCenter);
                var outline=n.gameObject.AddComponent<Outline>();outline.effectColor=C("f1d6a9");outline.effectDistance=new Vector2(1.3f,-1.3f);
            }
            breakBanner=Label(canvas,"侧后破阵！",0,0,1440,104,82,gold,true,TextAnchor.MiddleCenter);
            var bannerRect=breakBanner.rectTransform;bannerRect.anchorMin=bannerRect.anchorMax=bannerRect.pivot=new Vector2(.5f,.5f);bannerRect.anchoredPosition=Vector2.zero;
            var rim=breakBanner.gameObject.AddComponent<Outline>();rim.effectColor=C("572d25");rim.effectDistance=new Vector2(3,-3);
            breakBanner.gameObject.SetActive(false);
            var b=Panel("战前简报",canvas,54,70,481,721,ink);briefPanel=b.gameObject;
            Panel("卷边",b,0,0,481,5,C("ba915b"));
            Label(b,"斥 候 急 报",31,22,275,37,18,gold);Panel("魏军军印",b,385,26,60,60,C("984633"));Label(b,Hostile,385,24,60,63,36,paper,true,TextAnchor.MiddleCenter);
            Label(b,PlaceName,28,68,392,86,56,paper,true);Label(b,Friendly+"军 "+input.Player.Squads.Sum(s=>s.Soldiers).ToString("N0")+" 人迎战"+Hostile+"军",32,150,419,40,22,muted);
            Panel("分隔",b,32,206,414,1,C("66715d"));Label(b,"敌军兵势",32,221,414,42,25,paper,true);
            briefCount=Label(b,"",32,267,424,36,19,muted);composition=Label(b,"",32,307,425,93,19,gold);
            briefDetail=Label(b,"",32,404,421,44,24,paper,true);
            scout=Label(b,"",32,476,414,35,18,muted);ambush=Label(b,"",32,517,414,70,22,paper);
            if(CampaignMatch.Current==null)Button(b,"更换军师",32,628,154,55,()=>{scouted=!scouted;Brief();});
            Button(b,"点兵布阵   →",200,628,245,55,OpenDeployment,true);
        }
        void Brief(){
            hud.SetActive(false);briefPanel.SetActive(true);
            var known=ScoutedCounts();int total=known.Sum();
            briefCount.text=(AmbushKnown?"核实兵力　":"已探明兵力　")+total.ToString("N0")+" 人";
            string Row(int i)=>$"{IntelNames[i]} {known[i]:N0}（{Share(known[i],total)}）";
            composition.text=Row(3)+"　"+Row(2)+"\n"+Row(1)+"　"+Row(0)+"\n"+Row(4);
            if(CampaignMatch.Current!=null){
                briefDetail.text=Hostile+"军主将　"+input.Enemy.CommanderId;
                var general=CampaignMatch.Current.Player;
                scout.text=Friendly+"军主将　"+input.Player.CommanderId;
                if(general.Specialty>=0)scout.text+=$" · {general.Doctrine}";
                if(CampaignMatch.Current.Enemy.Specialty>=0)briefDetail.text+=" · "+CampaignMatch.Current.Enemy.Doctrine;
                ambush.text="已探明敌阵　"+ShapeNames[(int)input.Enemy.Shape];
                if(general.Specialty>=0)ambush.text+="\n"+new[]{"留枪正面迎骑，等敌骑撞上枪阵。","让盾队顶住正面，等敌阵露出破绽。","让弓队站定，等敌人离开盾阵掩护。","等前排牵住敌人，再让骑队绕侧。"}[general.Specialty];
                ambush.fontSize=18;ambush.text=CampaignMatch.Current.Enemy.Bounty+"\n"+general.Bounty;
                return;
            }
            briefDetail.text="阵法   "+data["Formation"]+"       主将   "+data["Personality"];
            scout.text="随军军师　·　谋略 "+Wisdom;
            ambush.text=AmbushKnown?"已识破伏兵：后阵尚有一千魏骑待命。":"斥候未探明魏军后阵。";
        }
        void UpdateHud(){
            if(!started||finished!=null)return;RefreshTacticalCues();DrawOpening();RefreshSelection();
            clock.text=$"{sim.Tick/60:00} : {sim.Tick%60:00}    "+(sim.Complete?"终局":paused?"暂停":sim.InPursuit?"追捕":"交战");
            if(sim.InPursuit){
                clock.text=$"脱逃倒计时 {Mathf.Max(0,sim.PursuitRemaining-slice):0.0} 秒";
                withdrawLabel.text="收兵";
            }
            int Total(BattleSide side)=>sim.Squads.Where(s=>s.Side==side&&!s.Routed&&s.Flight==FlightFate.None).Sum(s=>s.Soldiers);
            hanCount.text=Friendly+"　"+Total(BattleSide.Player).ToString("N0");RefreshLiveIntel();
            var stance=sim.CurrentStance(BattleSide.Player);
            int wait=Math.Max(0,sim.StanceReadyAt(BattleSide.Player)-sim.Tick-1);
            stanceStatus.text="全军 · "+stanceNames[(int)stance]+(wait>0?$"　切换冷却 {wait} 秒":"");
            for(int i=0;i<stanceButtons.Length;i++)
                stanceButtons[i].interactable=i!=(int)stance && stance!=Stance.Withdraw &&
                    wait==0 && pending==null && !sim.InPursuit && !sim.Complete;
            speedText.text=PlaybackRate+"×";pauseText.text=paused?"继续":"暂停";zoomText.text=closeView?"全阵":"近观";
            chaseBar.gameObject.SetActive(sim.InPursuit);
            if(sim.InPursuit)chaseBar.sizeDelta=new Vector2(290*Mathf.Clamp01((sim.PursuitRemaining-slice)/rules.Opportunities.ChaseTicks),7);
            for(int i=0;i<2;i++){
                string id=(i==0?input.Player:input.Enemy).CommanderGuardId;
                var plate=(RectTransform)standardNames[i].transform.parent;
                WarBand band=null;
                bool visible=id!=null && bands.TryGetValue(id,out band) && band.Root.activeSelf && (i==0 || !band.Squad.Concealed);
                plate.gameObject.SetActive(visible);
                if(visible)plate.anchoredPosition=LabelPosition(band)+new Vector2(-82,45);
            }
            float rem=focusUntil-visualTime;focus.SetActive(rem>0 && (sim.InPursuit || heroStage!=null || showHighlights && selectedBand==null && visualTime-breakTime>1.15f));
            if(rem>0){var vp=eye.WorldToViewportPoint(focusPoint);var a=heroStage!=null?heroSource:sim.InPursuit?chaser:null;
                var b=heroStage!=null?heroVictim:sim.InPursuit?fugitive:null;
                var pa=a!=null?eye.WorldToViewportPoint(a.Position):vp;
                var pb=b!=null?eye.WorldToViewportPoint(b.Position):vp;
                spot.SetVector("_Center",new Vector4(pa.x,pa.y,pb.x,pb.y));
                spot.SetFloat("_Strength",.66f*Mathf.Clamp01(rem*4));
                focusText.text=caption==""?"":caption+"！";focusText.color=Color.Lerp(C("c96b4e"),C("ffdc80"),Mathf.Clamp01(rem*2));}
        }
        void UpdateLossNotices(){
            lossLayer.gameObject.SetActive(finished==null || replaying);
            damage.RemoveAll(d=>d.Until<=visualTime);
            for(int i=0;i<notices.Length;i++){int idx=damage.Count-1-i;var n=notices[i];n.gameObject.SetActive(idx>=0);if(idx<0)continue;
                var item=damage[idx];float lift=item.Kind==ImpactKind.Stone?1.1f:0;
                var pt=eye.WorldToViewportPoint(item.Position+Vector2.up*(4.5f+lift+1-(item.Until-visualTime)));
                string cause=item.Kind==ImpactKind.Stone?"砲击":item.Kind==ImpactKind.Arrow?"箭伤":"交锋";
                n.rectTransform.anchoredPosition=new Vector2(pt.x*canvas.rect.width-77,-(1-pt.y)*canvas.rect.height);n.text=cause+" −"+item.Lost;}
        }
    }
}
