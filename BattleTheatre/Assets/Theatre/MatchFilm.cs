using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using WarringStates.BattleCore;
using WarringStates.BattleCore.FieldBattle;

namespace Hexi
{
    public sealed partial class Theatre
    {
        sealed class Moment{
            public int Tick, Priority;
            public string Subject, TrackedSquad;
            public decimal Shock;
            public bool Directed;

            public ContactFrame[] Frames;
            public string Victim;
            public string Title,Comment;
        }
        readonly List<Moment> film=new List<Moment>();
        readonly List<BattleCommand> orders=new List<BattleCommand>();
        readonly Dictionary<string,Queue<Vector2>> stoneAim=new Dictionary<string,Queue<Vector2>>();
        int[] featured=Array.Empty<int>();bool showAll;
        int[] ClipSet()=>showAll?Enumerable.Range(0,film.Count).ToArray():featured;
        Text switchList;
        FieldBattleSimulation finished;
        RectTransform resultSheet,replayStrip;
        Text replayCaption,replayNumber,resultSelection,replayFlag;
        bool replaying;
        int clip;
        float reelTime;
        const float ClipSeconds=5;
        string Friendly=>CampaignMatch.Current?.Player.Nation??"韩";
        string Hostile=>CampaignMatch.Current?.Enemy.Nation??"魏";
        string PlaceName=>CampaignMatch.Current?.Site??(ambushTrial?"河西林口":"河西秋原");
        string SideName(BattleSide s)=>s==BattleSide.Player?Friendly:Hostile;
        readonly Dictionary<string,string> formationNames=new Dictionary<string,string>();
        string FormationName(string id)=>formationNames[id];
        void NameFormations(ArmyInput army,string nation){
            var counts=new int[IntelNames.Length];
            foreach(var squad in army.Squads){
                int category=Category(squad.Id,squad.Unit,army.BatteryCrewId);
                int number=++counts[category];
                string ordinal=number<=10?"一二三四五六七八九十"[number-1].ToString():number.ToString();
                string troop=category==4?"砲":TroopNames[category];
                formationNames.Add(squad.Id,nation+troop+ordinal+"队");
            }
        }
        void ShowResult(){
            if(resultSheet!=null)return;
            finished=sim;pending=null;paused=false;
            foreach(var b in bands.Values)b.PauseDust(true);
            hud.SetActive(false);
            var r=sim.Report();var ink=C("26312b");var gold=C("e0b677");var paper=C("f7e6bf");
            film.Clear();
            foreach(var clipData in r.Clips){
                var ev=clipData.Event;
                film.Add(new Moment {Tick=ev.Anchor.Tick,Title=TitleOf(ev.Kind),Comment=ev.Caption,
                    Subject=ev.CommanderId,TrackedSquad=ev.SourceId,Victim=ev.TargetId,Frames=clipData.Frames,
                    Directed=orders.Any(o=>o.Id==ev.CommandId),Shock=ev.Impact,
                    Priority=ev.Kind==DirectorKind.CommanderCapture?6:ev.CutIn?4:ev.Kind==DirectorKind.Encirclement?3:1});
            }
            var match=CampaignMatch.Current;
            bool review=match?.Rewards!=null;
            int offset=review?122:0;
            resultSheet=Panel("战后军报",canvas,310,review?36:85,820,review?800:650,ink);var p=resultSheet;
            p.anchorMin=p.anchorMax=p.pivot=new Vector2(.5f,.5f);p.anchoredPosition=Vector2.zero;
            Panel("卷边",p,0,0,820,5,gold);Label(p,PlaceName+"战报",35,25,360,36,20,gold);
            string outcome=r.Outcome==BattleOutcome.Draw?"两军战平":r.Outcome==BattleOutcome.PlayerVictory?Friendly+"军得胜":Hostile+"军得胜";
            string timing=$"第 {r.DecisionTick} 秒判定　·　追捕 {r.ElapsedTicks-r.DecisionTick} 秒　·　{r.Reason}";
            if(review){
                Label(p,outcome,35,57,260,52,37,paper,true);
                Label(p,timing,296,57,501,52,19,paper);
                var panel=Panel("战后论功",p,25,118,770,147,C("35443b"));
                string note=match.Rewards(r);
                int line=note.IndexOf('\n');
                Label(panel,note.Substring(0,line),14,4,742,39,25,gold,true);
                Label(panel,note.Substring(line+1)+(firstSpecialtyMoment==null?"":"\n"+firstSpecialtyMoment),14,45,742,99,20,paper);
                if(match.Player.GeneralKey!="")
                    Button(p,"结算 · 查看"+match.Player.Commander,35,272,255,46,()=>match.Settle(r,match.Player.GeneralKey),true);
                if(match.Enemy.GeneralKey!="" && r.Armies.Single(a=>a.Side==BattleSide.Enemy).CommanderFlight==FlightFate.Captured)
                    Button(p,"结算 · 劝降"+match.Enemy.Commander,306,272,255,46,()=>match.Settle(r,match.Enemy.GeneralKey),true);
            }else{
                Label(p,outcome,32,66,650,76,49,paper,true);Label(p,timing,35,147,755,42,21,paper);
            }
            for(int i=0;i<2;i++){
                var a=r.Armies[i];int x=35+390*i;var s=a.Squads;
                Label(p,$"{SideName(a.Side)}军　{a.CommanderId}　{a.CommanderRating:0.##} 分",x,205+offset,375,43,23,gold,true);
                Label(p,$"完好 {s.Sum(v=>v.Returned):N0}　阵亡 {s.Sum(v=>v.Dead):N0}\n轻伤 {s.Sum(v=>v.LightWounded):N0}　重伤 {s.Sum(v=>v.HeavyWounded):N0}\n被俘 {s.Sum(v=>v.Captured):N0}　逃散 {s.Sum(v=>v.Escaped):N0}",x,257+offset,370,115,20,paper);
            }
            // Keep three different moments. Prefer measured morale/formation shocks and the player's orders.
            featured=Enumerable.Range(0,film.Count)
                .Where(i=>film[i].Priority>0)
                .OrderByDescending(i=>film[i].Priority)
                .ThenByDescending(i=>film[i].Directed)
                .ThenByDescending(i=>film[i].Shock)
                .GroupBy(i=>film[i].Title).Select(group=>group.First()).Take(3).ToArray();
            showAll=featured.Length==0;
            clip=featured.Length>0?featured[0]:0;
            resultSelection=Label(p,"",35,390+offset,745,70,23,gold);
            Button(p,"上一条",35,477+offset,130,47,()=>SelectClip(-1));
            Button(p,"下一条",178,477+offset,130,47,()=>SelectClip(1));
            var play=Button(p,"查看集锦",326,477+offset,225,47,PlayClip,true);
            play.transform.parent.GetComponent<Button>().interactable=film.Count>0;
            switchList=Button(p,"全部纪事",565,477+offset,217,47,()=>{showAll=!showAll;var list=ClipSet();if(list.Length>0)clip=list[0];SelectClip(0);});
            switchList.GetComponentInParent<Button>().interactable=featured.Length>0;
            if(commandHistory.Count>0){
                Text history=null;
                history=Button(p,"军令回看",35,545+offset,487,80,()=>ShowOrderHistory(history,1));
                ShowOrderHistory(history,0);
            }
            if(CampaignMatch.Current==null)Button(p,ambushTrial?"再演练一次":"返回军议",585,563,200,47,Restart);
            else Button(p,"结算并返回地图",550,563+offset,235,47,()=>match.Settle(r));
            SelectClip(0);
            if(review)ShowLaurels(r,match);
        }

        void ShowLaurels(BattleResultReport report,CampaignMatch match){
            var winner=report.Armies.OrderByDescending(a=>a.CommanderRating).ThenByDescending(a=>a.HighlightImpact).First();
            var force=winner.Side==BattleSide.Player?match.Player:match.Enemy;
            var card=Panel("论功",resultSheet,0,0,820,800,C("342c26"));
            card.GetComponent<Image>().raycastTarget=true;
            var texture=Portrait(force.GeneralKey,force.Commander,out var uv);
            var art=Place("主将立绘",card,220,64,380,380).gameObject.AddComponent<RawImage>();
            art.texture=texture;art.uvRect=uv;art.enabled=texture!=null;art.raycastTarget=false;
            Label(card,PlaceName+"之战 · "+(report.Outcome==BattleOutcome.Draw?"战平":report.Outcome==BattleOutcome.PlayerVictory?"得胜":"失利"),
                20,8,780,50,26,C("d4ae72"),true,TextAnchor.MiddleCenter);
            Label(card,"本场 MVP　"+force.Commander,20,444,780,68,44,C("ffe0a1"),true,TextAnchor.MiddleCenter);
            var rating=Label(card,"",80,517,660,48,30,C("f4dfbb"),true,TextAnchor.MiddleCenter);
            var bar=Panel("战评",card,100,578,0,9,C("e5ad53"));
            var promoted=Label(card,match.Promoted?.Invoke(report,winner.Side)==true?"破 境　·　晋 星":force.Rank,
                40,602,740,48,28,C("ffcf67"),true,TextAnchor.MiddleCenter);
            StartCoroutine(RevealScore());
            System.Collections.IEnumerator RevealScore(){
                for(float t=0;card && card.gameObject.activeInHierarchy;t+=Time.unscaledDeltaTime){
                    float pct=Mathf.SmoothStep(0,1,Mathf.Clamp01(t/.9f));
                    rating.text=$"统军战评　{(float)winner.CommanderRating*pct:0.00}";
                    bar.sizeDelta=new Vector2(62*(float)winner.CommanderRating*pct,9);
                    promoted.color=new Color(1,.82f,.43f,pct);
                    if(pct>=1)yield break;
                    yield return null;
                }
            }
            Button(card,"战报与集锦",52,712,202,55,()=>card.gameObject.SetActive(false));
            Button(card,"下一拍",288,712,235,55,()=>match.Settle(report),true);
            Button(card,"跳过仪式",560,712,206,55,()=>{match.SkipCeremony=true;match.Settle(report);});
        }
        void Restart()=>UnityEngine.SceneManagement.SceneManager.LoadScene("Field");
        void SelectClip(int delta){
            if(film.Count==0){resultSelection.text="本场无关键事件";return;}
            var list=ClipSet();var current=Math.Max(0,Array.IndexOf(list,clip));
            var index=(current+delta+list.Length)%list.Length;clip=list[index];var m=film[clip];
            switchList.text=featured.Length==0?"本场无精选":showAll?"查看精选":"全部纪事（"+film.Count+"）";
            string detail=m.Title=="万箭齐发"?"　"+m.Comment.Split('·')[0].Trim():"";
            resultSelection.text=$"{(showAll?"战场纪事":"本场精选")}　{index+1} / {list.Length}\n第 {m.Tick} 秒　{m.Subject} {m.Title}"+detail;
        }
        void PlayClip(){
            if(film.Count==0||finished==null)return;
            replaying=true;paused=false;reelTime=0;
            var m=film[clip];bool breach=m.Title=="单骑破阵";int start=m.Frames[0].Tick;
            sim=new FieldBattleSimulation(rules,input);
            // Warm up the lead-in, including projectiles already in flight, on a disposable battle.
            int warm=Math.Max(0,start-rules.Tactics.StoneFlight-(int)FieldCasualties.Lifetime-2);
            while(sim.Tick<warm)sim.Advance(OrdersAt(sim.Tick+1));
            volley.Clear();fallen.Clear();impacts.Clear();damage.Clear();stoneAim.Clear();focusUntil=0;shake=0;breakTime=-100;
            BindSimulation();visualTime=sim.Tick;slice=0;
            warming=true;
            while(sim.Tick<start){
                Advance();StepVisuals(0,0);
                StepVisuals(Volley.ArrowImpactTime,Volley.ArrowImpactTime);
                StepVisuals(1-Volley.ArrowImpactTime,1);
            }
            if(!sim.Complete)Advance();
            if(breach && start>0){slice=.65f;StepVisuals(slice,slice);}
            warming=false;
            resultSheet.gameObject.SetActive(false);
            if(replayStrip==null){
                replayStrip=Place("集锦字幕",canvas,0,0,1440,900);
                replayStrip.anchorMin=Vector2.zero;replayStrip.anchorMax=Vector2.one;replayStrip.offsetMin=replayStrip.offsetMax=Vector2.zero;
                var upper=Panel("上遮幅",replayStrip,0,0,1440,46,C("181c19"));
                upper.anchorMax=new Vector2(1,1);upper.sizeDelta=new Vector2(0,46);
                replayNumber=Label(upper,"",27,2,450,42,18,C("dec58f"));
                var back=Button(upper,"返回战报",0,4,130,38,EndClip);
                var br=(RectTransform)back.transform.parent;br.anchorMin=br.anchorMax=new Vector2(1,1);br.anchoredPosition=new Vector2(-151,-4);
                replayFlag=Label(replayStrip,"",0,0,220,40,24,C("ffedbc"),true,TextAnchor.MiddleCenter);
                var flagOutline=replayFlag.gameObject.AddComponent<Outline>();flagOutline.effectColor=C("533729");
                var lower=Panel("下遮幅",replayStrip,0,0,1440,94,C("181c19"));
                lower.anchorMin=Vector2.zero;lower.anchorMax=new Vector2(1,0);lower.sizeDelta=new Vector2(0,94);lower.anchoredPosition=new Vector2(0,94);
                replayCaption=Label(lower,"",20,6,1400,80,29,C("faeccc"),true,TextAnchor.MiddleCenter);
                replayCaption.rectTransform.anchorMax=new Vector2(1,1);replayCaption.rectTransform.sizeDelta=new Vector2(-40,80);
            }
            replayStrip.gameObject.SetActive(true);replayNumber.text=$"战 场 集 锦　/　第 {m.Tick} 秒　　 0.5 ×";
            UpdateReplayCaption();
            foreach(var b in bands.Values)b.PauseDust(false);
        }
        void UpdateReplayCaption(){
            var moment=film[clip];
            bool tracking=moment.TrackedSquad!=null && bands.ContainsKey(moment.TrackedSquad);
            replayFlag.gameObject.SetActive(tracking);
            if(tracking){
                var position=eye.WorldToViewportPoint(bands[moment.TrackedSquad].Position+Vector2.up*2.1f);
                replayFlag.rectTransform.anchoredPosition=new Vector2(position.x*canvas.rect.width-110,
                    (position.y-1)*canvas.rect.height-2);
                replayFlag.text=moment.Subject+" · "+FormationName(moment.TrackedSquad);
            }
            replayCaption.text=sim.Tick>=moment.Tick?moment.Comment:
                moment.Title=="帅旗被俘"?moment.Subject+"正在撤离，追兵能截住帅旗吗？":
                moment.Title=="拒马拦截"?"敌骑逼近，枪阵能否接住这次冲锋？":
                moment.Title=="单骑破阵"?"骑队正在绕侧，敌阵会被冲开吗？":moment.Subject+"指向"+FormationName(moment.Victim)+"，"+FormationName(moment.TrackedSquad)+"即将出手！";
        }
        BattleCommand[] OrdersAt(int tick)=>orders.Where(c=>c.Tick==tick).ToArray();
        void EndClip(){
            FinishHero();whinny.Stop();replaying=false;sim=finished;BindSimulation();
            volley.Clear();fallen.Clear();impacts.Clear();damage.Clear();stoneAim.Clear();focusUntil=0;shake=0;breakTime=-100;
            foreach(var b in bands.Values){b.Animate(1,0,0,false);b.PauseDust(true);}
            replayStrip.gameObject.SetActive(false);resultSheet.gameObject.SetActive(true);UpdateLossNotices();FrameCamera(0);
        }
    }
}
