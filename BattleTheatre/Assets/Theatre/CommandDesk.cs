using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using WarringStates.BattleCore;
using WarringStates.BattleCore.FieldBattle;

namespace Hexi
{
    public sealed partial class Theatre
    {
        Text strikeButton,withdrawLabel,reticle;

        float openingSlow;
        Image[] edgeGlow;
        void ResetWithdraw(){if(withdrawLabel!=null)withdrawLabel.text="撤退";}
        FieldSquad[] Own()=>sim.Squads.Where(s=>s.Side==BattleSide.Player && s.Soldiers>0 && s.Flight==FlightFate.None).ToArray();
        FieldSquad[] VisibleEnemy()=>sim.Squads.Where(s=>s.Side==BattleSide.Enemy && s.Active && !s.Concealed).ToArray();
        void QuickOrder(CommandType type){
            if(pending!=null || sim.Complete)return;
            var cue=friendlyWindow;
            var guard=sim.ExposedCommander(BattleSide.Player);
            var actor=selectedBand?.Squad ?? cue?.Actor ?? Own().Where(s=>s.Active && s.Id!=input.Player.BatteryCrewId)
                .OrderByDescending(s=>s.Unit==UnitType.Cavalry).FirstOrDefault();
            var target=guard ?? markedBand?.Squad ?? cue?.Target ?? VisibleEnemy().OrderByDescending(s=>s.Unit==UnitType.Archer).FirstOrDefault();
            if(guard!=null && selectedBand==null && chaser?.Squad.Active==true)actor=chaser.Squad;
            if(type==CommandType.Charge && guard==null && cue!=null){
                actor=cue.Actor;target=cue.Target;type=cue.Recommended;
            }
            if((type==CommandType.Charge || type==CommandType.Feint) && target==null || actor==null)return;
            SubmitOrder(type,null,type==CommandType.Feint?null:actor.Id,
                type==CommandType.Charge || type==CommandType.ExploitOpening || type==CommandType.Feint?target?.Id:null);
            openingSlow=0;ClearSelection();
        }
        void OpenTacticalCue(bool threat){
            if(!threat){QuickOrder(CommandType.Charge);return;}
            if(hostileWindow==null)return;
            selectedBand=bands[hostileWindow.Target.Id];markedBand=bands[hostileWindow.Actor.Id];RefreshSelection();
        }
        void DrawOpening(){
            bool visible=friendlyWindow!=null && !sim.InPursuit;
            if(!paused)openingSlow=Mathf.Max(0,openingSlow-Time.unscaledDeltaTime);
            float wave=(1+Mathf.Sin(Time.unscaledTime*9))*.5f;
            strikeButton.transform.parent.localScale=Vector3.one*(visible?1+.06f*wave:1);
            strikeButton.text=sim.InPursuit?"截住敌帅":visible?"抓住战机":"突击敌阵";
            foreach(var edge in edgeGlow)edge.color=new Color(1,.38f+.3f*wave,.09f,visible?.3f+.5f*wave:0);
            reticle.transform.parent.gameObject.SetActive(visible);
            if(visible){
                var point=LabelPosition(bands[friendlyWindow.TargetId]);
                ((RectTransform)reticle.transform.parent).anchoredPosition=point+new Vector2(-54,12);
                reticle.color=Color.Lerp(C("ffac69"),Color.white,wave);
            }
        }
        void RefreshTacticalCues(){
            if(cueTick==sim.Tick)return;
            cueTick=sim.Tick;
            var previous=friendlyWindow;
            friendlyWindow=sim.Opportunity(BattleSide.Player);
            if(friendlyWindow==null)openingSlow=0;
            else if(previous?.OpenedAt!=friendlyWindow.OpenedAt)openingSlow=2.5f;
            hostileWindow=sim.Opportunity(BattleSide.Enemy);
            WatchOpening(friendlyWindow);WatchOpening(hostileWindow);
            var guard=sim.ExposedCommander(BattleSide.Player);
            void Show(Text label,string message){
                label.transform.parent.gameObject.SetActive(message!=null);
                if(message!=null)label.text=message+"  ›";
            }
            string Hint(TacticalOpportunity cue)=>cue.Action+"　"+FormationName(cue.Actor.Id)+" → "+FormationName(cue.Target.Id);
            var general=CampaignMatch.Current?.Player;
            string lead=friendlyWindow!=null && general?.Specialty==(int)friendlyWindow.Actor.Unit?general.Commander+"所部　":"战机　";
            Show(friendlyCue,guard!=null?"追捕　"+input.Enemy.CommanderId+" 随 "+FormationName(guard.Id)+" 撤退":
                friendlyWindow==null?null:lead+Hint(friendlyWindow));
            string Counter(UnitType unit){
                switch(unit){
                    case UnitType.Archer:return "敌弓瞄准，可回撤或用盾掩护";
                    case UnitType.Spear:return "正面枪阵，可换目标或绕侧";
                    case UnitType.Shield:return "敌盾迫近，可回撤或增援";
                    default:return "敌骑绕侧，可回防或投入后备";
                }
            }
            Show(hostileCue,hostileWindow==null?null:"威胁　"+FormationName(hostileWindow.Target.Id)+"　"+Counter(hostileWindow.Actor.Unit));
        }

        void SubmitOrder(CommandType type,Stance? stance,string actor,string target){
            if(pending!=null || sim.Complete)return;
            ResetWithdraw();
            pending=new BattleCommand{Id="dispatch/"+(sim.Tick+1),Side=BattleSide.Player,Tick=sim.Tick+1,
                Type=type,Stance=stance,SquadId=actor,TargetSquadId=target};
            receipt.text=$"{(actor==null?"全军":FormationName(actor))} 军令已排至第 {pending.Tick} 秒"+(paused?"　·　点继续执行":"");
        }
    }
}
