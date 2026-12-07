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
        RectTransform orderPanel;
        Text actorLabel,enemyLabel,budgetLabel,chargeHint;
        int actorIndex,enemyIndex;
        BattleOutcome? battleOutcome;
        Text withdrawLabel, primaryOrder, secondaryOrder, moreOrders;
        RectTransform extraOrders;
        bool expandedOrders;
        void ResetWithdraw(){if(withdrawLabel!=null)withdrawLabel.text="全军撤退";}
        FieldSquad cueActor, cueTarget;
        void ToggleOrders(){
            if(sim.Complete||replaying)return;
            ClearSelection();ResetWithdraw();
            cueActor=null;cueTarget=null;
            if(orderPanel==null){
                var seen=VisibleEnemy();
                var horse=Own().FirstOrDefault(s=>s.Unit==UnitType.Cavalry && s.Active);
                var archer=seen.Where(s=>s.Unit==UnitType.Archer && s.Id!=input.Enemy.BatteryCrewId)
                    .OrderBy(s=>horse==null?0:Math.Abs(s.X-horse.X)+Math.Abs(s.Y-horse.Y)).FirstOrDefault();
                enemyIndex=Math.Max(0,Array.IndexOf(seen,archer));
                orderPanel=Panel("临阵调度",canvas,24,0,550,206,C("27332e"));
                orderPanel.anchorMin=orderPanel.anchorMax=Vector2.zero;
                orderPanel.anchoredPosition=new Vector2(24,350);
                var p=orderPanel;p.GetComponent<Image>().raycastTarget=true;
                Label(p,"临阵军令",16,6,205,42,27,C("f1dfb5"),true);
                moreOrders=Button(p,"更多军令",314,8,116,36,()=>{expandedOrders=!expandedOrders;RefreshOrders();});
                Button(p,"收起",440,8,94,36,CloseOrders);
                actorLabel=Button(p,"",16,54,254,40,()=>{cueActor=null;actorIndex++;RefreshOrders();});
                enemyLabel=Button(p,"",280,54,254,40,()=>{cueTarget=null;enemyIndex++;RefreshOrders();});
                chargeHint=Label(p,"",16,98,518,44,18,C("f3d49d"));
                primaryOrder=Button(p,"突击目标",16,150,254,44,()=>{
                    var a=Own();if(a.Length==0)return;
                    var unit=a[actorIndex%a.Length];
                    Queue(unit.Reserve?CommandType.DeployReserve:CommandType.Charge,null);
                },true);
                secondaryOrder=Button(p,"坚守",280,150,254,44,()=>Queue(sim.InPursuit?CommandType.EndPursuit:CommandType.Hold,null));
                extraOrders=Place("其他军令",p,0,205,550,140);
                void Extra(string name,int col,int row,Action action){
                    Button(extraOrders,name,16+col*132,row*43,122,38,action);
                }
                Extra("回撤",0,0,()=>Queue(CommandType.FallBack,null));
                Extra("骑兵冲锋",1,0,OrderCavalry);
                Extra("伏骑入林 / 出击",2,0,()=>{Maneuver();if(pending!=null)CloseOrders();});
                withdrawLabel=Button(extraOrders,"全军撤退",412,0,122,38,()=>{
                    if(withdrawLabel.text=="确认撤退")Queue(CommandType.SetStance,Stance.Withdraw);
                    else withdrawLabel.text="确认撤退";
                });
                Extra("击鼓催阵",0,1,()=>Queue(CommandType.Rally,null));
                Extra("死战破阵",1,1,()=>Queue(CommandType.Breakthrough,null));
                Extra("声东击西",2,1,()=>Queue(CommandType.Feint,null));
                budgetLabel=Label(extraOrders,"",16,87,514,34,17,C("e4bb72"));
            }else if(orderPanel.gameObject.activeSelf){CloseOrders();return;}
            else orderPanel.gameObject.SetActive(true);
            expandedOrders=false;
            RefreshOrders();
        }
        void RefreshTacticalCues(){
            if(cueTick==sim.Tick)return;
            cueTick=sim.Tick;
            friendlyWindow=sim.Opportunity(BattleSide.Player);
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

        void OpenTacticalCue(bool threat){
            var guard=sim.ExposedCommander(BattleSide.Player);
            var cue=threat?hostileWindow:friendlyWindow;
            if(guard==null && cue==null)return;
            if(!threat && guard==null && cue.Actor.Unit==UnitType.Archer){
                CloseOrders();
                selectedBand=bands[cue.Actor.Id];markedBand=bands[cue.Target.Id];
                volleySelection=true;intelPanel.gameObject.SetActive(false);
                RefreshSelection();return;
            }
            if(orderPanel==null || !orderPanel.gameObject.activeSelf)ToggleOrders();
            var own=Own();
            var enemies=OrderTargets();
            var target=guard ?? (threat?cue.Actor:cue.Target);
            var actor=guard==null?(threat?cue.Target:cue.Actor):
                own.Where(s=>s.Active && s.Id!=input.Player.BatteryCrewId)
                    .OrderBy(s=>Math.Abs(s.X-guard.X)+Math.Abs(s.Y-guard.Y)).FirstOrDefault();
            cueActor=actor;cueTarget=target;
            actorIndex=Math.Max(0,Array.IndexOf(own,actor));
            enemyIndex=Math.Max(0,Array.IndexOf(enemies,target));
            RefreshOrders();
        }

        FieldSquad[] OrderTargets(){
            if(!sim.InPursuit)return VisibleEnemy();
            var guard=sim.ExposedCommander(BattleSide.Player);
            return guard==null?Array.Empty<FieldSquad>():new[]{guard};
        }

        void CloseOrders(){
            cueActor=null;cueTarget=null;
            if(orderPanel!=null)orderPanel.gameObject.SetActive(false);
        }

        bool ResolveCue(FieldSquad[] own,FieldSquad[] enemies){
            if(cueActor!=null)actorIndex=Array.IndexOf(own,cueActor);
            if(cueTarget!=null)enemyIndex=Array.IndexOf(enemies,cueTarget);
            if(actorIndex>=0 && enemyIndex>=0 && (cueActor==null || cueActor.Active))return true;
            actorIndex=enemyIndex=0;
            CloseOrders();
            lastEvent.text="战况已变，重新选择编队或目标";
            return false;
        }
        FieldSquad[] Own()=>sim.Squads.Where(s=>s.Side==BattleSide.Player&&s.Soldiers>0&&s.Flight==FlightFate.None).ToArray();
        FieldSquad[] VisibleEnemy()=>sim.Squads.Where(s=>s.Side==BattleSide.Enemy&&s.Active&&!s.Concealed).ToArray();
        FieldSquad ChargeRider(FieldSquad[] own,FieldSquad target){
            var selected=own.Length>0?own[actorIndex%own.Length]:null;
            if(selected?.Unit==UnitType.Cavalry && selected.Active)return selected;
            return own.Where(s=>s.Unit==UnitType.Cavalry && s.Active).OrderBy(s=>target==null?0:Math.Abs(s.X-target.X)+Math.Abs(s.Y-target.Y)).FirstOrDefault();
        }
        void OrderCavalry(){
            if(pending!=null)return;
            var own=Own();var enemies=OrderTargets();
            if(!ResolveCue(own,enemies))return;
            var target=enemies.Length==0?null:enemies[enemyIndex%enemies.Length];
            var rider=ChargeRider(own,target);
            if(rider==null){
                int reserve=Array.FindIndex(own,s=>s.Unit==UnitType.Cavalry && s.Reserve);
                if(reserve>=0)actorIndex=reserve;
                RefreshOrders();return;
            }
            if(target==null || sim.Tick+1<sim.LocalReadyAt(BattleSide.Player))return;
            cueActor=rider;actorIndex=Array.IndexOf(own,rider);
            Queue(CommandType.Charge,null);
        }
        void RefreshOrders(){
            if(orderPanel==null||!orderPanel.gameObject.activeSelf)return;
            var a=Own();var e=OrderTargets();
            if(!ResolveCue(a,e))return;
            string Name(FieldSquad s)=>FormationName(s.Id)+"　"+s.Soldiers+(s.Reserve?" 后备":"");
            actorLabel.text=a.Length==0?"无可用编队":"我军　"+Name(a[actorIndex%a.Length])+" ›";
            enemyLabel.text=e.Length==0?"无可见目标":"敌军　"+Name(e[enemyIndex%e.Length])+" ›";
            var target=e.Length==0?null:e[enemyIndex%e.Length];
            var unit=a.Length>0?a[actorIndex%a.Length]:null;
            bool pursuit=sim.InPursuit;
            bool canOrder=!pursuit || battleOutcome==BattleOutcome.PlayerVictory;
            bool extra=expandedOrders && !pursuit;
            extraOrders.gameObject.SetActive(extra);
            moreOrders.transform.parent.gameObject.SetActive(!pursuit);
            moreOrders.text=extra?"简要军令":"更多军令";
            int height=extra?337:206;
            orderPanel.sizeDelta=new Vector2(550,height);
            orderPanel.anchoredPosition=new Vector2(24,height+140);
            int wait=Math.Max(0,sim.LocalReadyAt(BattleSide.Player)-sim.Tick-1);
            bool reserve=unit!=null && unit.Reserve;
            primaryOrder.text=reserve?"投入后备":pursuit?"追击帅旗":"突击目标";
            secondaryOrder.text=pursuit?"结束追捕":"坚守";
            primaryOrder.GetComponentInParent<Button>().interactable=canOrder && pending==null && unit!=null &&
                (reserve || (unit.Active && target!=null && (wait==0 && (!pursuit || unit.Id!=input.Player.BatteryCrewId))));
            secondaryOrder.GetComponentInParent<Button>().interactable=canOrder && pending==null && (pursuit || (unit!=null && unit.Active && wait==0));
            chargeHint.text=!canOrder?"我军正在撤离。":pursuit?(target==null?"敌帅已离开视野，可收兵。":"敌帅 "+input.Enemy.CommanderId+" 随"+FormationName(target.Id)+"撤离。"):
                reserve?"后备一旦入场，本战不能再撤回后备。":
                wait>0?$"局部令还需 {wait} 秒":unit==null?"无可用编队":sim.DescribeAction(unit,FormationName);
            budgetLabel.text=$"军威 {sim.Authority(BattleSide.Player):0}　局部令冷却 {Math.Max(0,sim.LocalReadyAt(BattleSide.Player)-sim.Tick-1)} 秒";
        }
        void Queue(CommandType type,Stance? stance){
            if(pending!=null)return;
            var a=Own();var e=OrderTargets();
            if(!ResolveCue(a,e))return;
            var actor=a.Length==0?null:a[actorIndex%a.Length];
            var target=e.Length==0?null:e[enemyIndex%e.Length];
            bool needsActor=type!=CommandType.SetStance&&type!=CommandType.Feint&&type!=CommandType.EndPursuit;
            SubmitOrder(type,stance,needsActor?actor?.Id:null,
                type==CommandType.Feint||type==CommandType.Charge?target?.Id:null);
            CloseOrders();
        }
        void SubmitOrder(CommandType type,Stance? stance,string actor,string target){
            ResetWithdraw();
            pending=new BattleCommand{Id="dispatch/"+(sim.Tick+1),Side=BattleSide.Player,Tick=sim.Tick+1,
                Type=type,Stance=stance,SquadId=actor,TargetSquadId=target};
            receipt.text=$"{(actor==null?"全军":FormationName(actor))} 军令已排至第 {pending.Tick} 秒"+(paused?"　·　点继续执行":"");
        }
    }
}
