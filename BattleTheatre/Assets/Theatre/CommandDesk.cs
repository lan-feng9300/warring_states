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
        Text withdrawLabel;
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
                orderPanel=Panel("临阵调度",canvas,34,260,645,532,C("27332e"));var p=orderPanel;p.GetComponent<Image>().raycastTarget=true;
                Label(p,"军令台",20,13,240,52,31,C("f1dfb5"),true);
                Button(p,"收起",528,16,96,42,ToggleOrders);
                actorLabel=Button(p,"",20,74,290,47,()=>{cueActor=null;actorIndex++;RefreshOrders();});
                enemyLabel=Button(p,"",325,74,299,47,()=>{cueTarget=null;enemyIndex++;RefreshOrders();});
                string[] names={"全军稳守","全军强攻","侧翼包抄","全军撤退","坚守","突击目标","回撤","投入后备","击鼓催阵","死战破阵","声东击西","结束追捕"};
                var types=new[]{CommandType.Hold,CommandType.Charge,CommandType.FallBack,CommandType.DeployReserve,CommandType.Rally,CommandType.Breakthrough,CommandType.Feint,CommandType.EndPursuit};
                for(int i=0;i<12;i++){
                    int n=i;var label=Button(p,names[i],20+(i%4)*153,145+(i/4)*62,145,48,
                        ()=>{
                            if(n==3 && withdrawLabel.text=="全军撤退"){withdrawLabel.text="确认撤退";return;}
                            ResetWithdraw();
                            Queue(n<4?CommandType.SetStance:types[n-4],n<4?(Stance?)n:null);
                        });
                    if(n==3)withdrawLabel=label;
                }
                Button(p,"骑兵冲锋",20,337,155,52,OrderCavalry,true);
                chargeHint=Label(p,"",187,333,437,60,19,C("f3d49d"));
                Button(p,"伏骑入林 / 出击",20,432,245,48,()=>{Maneuver();if(pending!=null)CloseOrders();});
                budgetLabel=Label(p,"",275,425,352,65,17,C("e4bb72"));
            }else orderPanel.gameObject.SetActive(!orderPanel.gameObject.activeSelf);
            RefreshOrders();
        }
        void RefreshTacticalCues(){
            if(cueTick==sim.Tick)return;
            cueTick=sim.Tick;
            friendlyWindow=sim.Opportunity(BattleSide.Player);
            hostileWindow=sim.Opportunity(BattleSide.Enemy);
            var guard=sim.ExposedCommander(BattleSide.Player);
            void Show(Text label,string message){
                label.transform.parent.gameObject.SetActive(message!=null);
                if(message!=null)label.text=message+"  ›";
            }
            string Hint(TacticalOpportunity cue)=>cue.Action+"　"+FormationName(cue.Actor.Id)+" → "+FormationName(cue.Target.Id);
            Show(friendlyCue,guard!=null?"追捕　"+input.Enemy.CommanderId+" 随 "+FormationName(guard.Id)+" 撤退":
                friendlyWindow==null?null:"战机　"+Hint(friendlyWindow));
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
            var rider=ChargeRider(a,target);int wait=Math.Max(0,sim.LocalReadyAt(BattleSide.Player)-sim.Tick-1);
            chargeHint.text=rider==null?(a.Any(s=>s.Unit==UnitType.Cavalry&&s.Reserve)?"骑队在后备：先选骑队投入后备":"没有可用骑队"):
                target==null?"等待可见敌军":$"{FormationName(rider.Id)} → {FormationName(target.Id)}"+(wait>0?$"　冷却 {wait} 秒":"");
            if(sim.InPursuit && target!=null)
                chargeHint.text="选追兵，再点「突击目标」追赶帅旗 "+FormationName(target.Id);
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
