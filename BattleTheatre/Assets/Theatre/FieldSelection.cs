using System;
using System.Collections.Generic;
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
        WarBand selectedBand, markedBand;
        RectTransform pickSurface, selectionBar, sightLine;
        Text selectionTitle, selectionDetail, selectionState, actorTag, targetTag, selectionClock, receipt;
        Button attackButton, holdButton, fallBackButton;
        bool slowSelection=true,volleySelection;
        bool KeepVolley=>volleySelection && markedBand!=null && selectedBand.Squad.TargetId==markedBand.Squad.Id;
        sealed class OrderReceipt {
            public BattleCommand Order;
            public string Message;
        }
        readonly List<OrderReceipt> commandHistory=new List<OrderReceipt>();
        readonly List<OrderReceipt> awaitingHit=new List<OrderReceipt>();
        OrderReceipt displayedReceipt;
        int receiptIndex;

        float CommandSpeed => selectedBand!=null && slowSelection ? .2f : speed;

        void BuildSelection(RectTransform parent){
            pickSurface=Panel("战场点选",parent,0,0,0,0,Color.clear);
            pickSurface.SetAsFirstSibling();
            pickSurface.anchorMin=Vector2.zero;pickSurface.anchorMax=Vector2.one;
            pickSurface.offsetMin=pickSurface.offsetMax=Vector2.zero;
            pickSurface.GetComponent<Image>().raycastTarget=true;
            var trigger=pickSurface.gameObject.AddComponent<EventTrigger>();
            var click=new EventTrigger.Entry{eventID=EventTriggerType.PointerClick};
            click.callback.AddListener(data=>{
                var pointer=(PointerEventData)data;
                if(pointer.button==PointerEventData.InputButton.Left)PickFormation(pointer.position);
            });
            trigger.triggers.Add(click);

            var linkColor=C("e4b75e");
            sightLine=Panel("指向",pickSurface,0,0,0,2,linkColor);
            sightLine.pivot=new Vector2(0,.5f);
            actorTag=Marker("我军",C("224a43"));
            targetTag=Marker("目标",C("863e30"));
            selectionBar=Panel("战场指挥",parent,24,0,790,116,C("24352e"));
            selectionBar.anchorMin=selectionBar.anchorMax=Vector2.zero;
            selectionBar.anchoredPosition=new Vector2(24,208);
            selectionBar.GetComponent<Image>().raycastTarget=true;
            selectionTitle=Label(selectionBar,"",16,4,505,32,21,C("f4e5c4"),true);
            selectionDetail=Label(selectionBar,"",16,37,756,28,18,C("e2c995"));
            selectionClock=Button(selectionBar,"选队慢速",520,6,152,34,()=>{slowSelection=!slowSelection;RefreshSelection();});
            Button(selectionBar,"取消",686,6,88,34,ClearSelection);
            holdButton=ActionButton("就地坚守",16,CommandType.Hold);
            attackButton=ActionButton("突击目标",193,CommandType.Charge);
            fallBackButton=ActionButton("回撤",370,CommandType.FallBack);
            selectionState=Label(selectionBar,"",548,70,222,36,18,C("efdeb5"));
            var r=Panel("指挥回执",parent,24,0,690,38,C("28332e"));
            r.anchorMin=r.anchorMax=Vector2.zero;r.anchoredPosition=new Vector2(24,128);
            receipt=Label(r,"点己方编队开始指挥",12,0,666,38,19,C("f2dcac"));
            ClearSelection();
        }

        Text Marker(string title,Color color){
            var chip=Panel(title,pickSurface,0,0,155,29,color);
            chip.pivot=new Vector2(.5f,0);
            return Label(chip,title,0,0,155,29,16,Color.white,false,TextAnchor.MiddleCenter);
        }

        Button ActionButton(string title,int x,CommandType type){
            return Button(selectionBar,title,x,70,161,36,()=>SendSelection(type),type==CommandType.Charge)
                .GetComponentInParent<Button>();
        }

        bool CanMark(FieldSquad s) => s.Side==BattleSide.Enemy && !s.Concealed &&
            (sim.InPursuit ? sim.ExposedCommander(BattleSide.Player)==s : s.Active);

        void PickFormation(Vector2 screen){
            if(!started || replaying || sim.Complete || pending!=null || (orderPanel!=null && orderPanel.gameObject.activeSelf))return;
            var point=(Vector2)eye.ScreenToWorldPoint(new Vector3(screen.x,screen.y,-eye.transform.position.z));
            WarBand nearest=null;
            float best=1;
            foreach(var band in bands.Values){
                var s=band.Squad;
                if(!band.Root.activeSelf || (s.Side==BattleSide.Player ? !s.Active : !CanMark(s)))continue;
                var delta=point-band.Position-Vector2.up*.5f;
                var radius=band.Footprint;
                float distance=delta.x*delta.x/(radius*radius)+delta.y*delta.y/((radius+.65f)*(radius+.65f));
                if(distance<best){nearest=band;best=distance;}
            }
            if(nearest==null){ClearSelection();return;}
            if(nearest.Squad.Side==BattleSide.Player){
                if(nearest.Squad.Id==input.Player.BatteryCrewId){
                    ClearSelection();receipt.text="固定砲位自行选敌与装填";return;
                }
                selectedBand=nearest;markedBand=null;volleySelection=false;
                if(intelPanel!=null)intelPanel.gameObject.SetActive(false);
            }else if(selectedBand!=null)markedBand=nearest;
            else {receipt.text="先点己方编队，再点可见敌队";return;}
            RefreshSelection();
        }

        void ClearSelection(){
            selectedBand=null;markedBand=null;volleySelection=false;
            selectionBar.gameObject.SetActive(false);
            actorTag.transform.parent.gameObject.SetActive(false);
            targetTag.transform.parent.gameObject.SetActive(false);
            sightLine.gameObject.SetActive(false);
            receipt.transform.parent.gameObject.SetActive(true);
        }

        Vector2 LabelPosition(WarBand band){
            var view=eye.WorldToViewportPoint(band.Position+Vector2.up*1.8f);
            return new Vector2(view.x*pickSurface.rect.width,(view.y-1)*pickSurface.rect.height);
        }

        void PlaceMarker(Text tag,WarBand band,string title){
            var rect=(RectTransform)tag.transform.parent;
            rect.gameObject.SetActive(band!=null);
            if(band==null)return;
            rect.anchoredPosition=LabelPosition(band);
            tag.text=title+" "+FormationName(band.Squad.Id);
        }

        void RefreshSelection(){
            if(selectedBand==null)return;
            var s=selectedBand.Squad;
            if(!s.Active || (sim.InPursuit && sim.ExposedCommander(BattleSide.Player)==null)){
                ClearSelection();receipt.text="当前编队或追捕目标已退出，请重新选队";return;
            }
            if(markedBand!=null && !CanMark(markedBand.Squad)){
                ClearSelection();receipt.text="原目标已脱离，请重新点选";return;
            }
            selectionBar.gameObject.SetActive(true);
            receipt.transform.parent.gameObject.SetActive(false);
            PlaceMarker(actorTag,selectedBand,"我军");
            PlaceMarker(targetTag,markedBand,"目标");
            sightLine.gameObject.SetActive(markedBand!=null);
            if(markedBand!=null){
                var from=LabelPosition(selectedBand);
                var delta=LabelPosition(markedBand)-from;
                sightLine.anchoredPosition=from;
                sightLine.sizeDelta=new Vector2(delta.magnitude,2.5f);
                sightLine.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg);
            }
            int wait=Math.Max(0,sim.LocalReadyAt(BattleSide.Player)-sim.Tick-1);
            selectionClock.text=slowSelection?"选队慢速  ·  开":"选队慢速  ·  关";
            selectionTitle.text=$"{FormationName(s.Id)}　{s.Soldiers} 人　士气 {s.Morale:0}　阵型 {s.Formation:0}　精力 {s.Energy:0}";
            selectionState.text="当前 · "+sim.DescribeAction(s,FormationName);
            string hint=markedBand==null?"点选敌阵预览突击":sim.InPursuit?"帅旗撤退，追兵需实际赶到":
                sim.DescribeContact(s,markedBand.Squad);
            selectionDetail.text=(markedBand==null?"":FormationName(markedBand.Squad.Id)+"　")+hint+
                (wait>0?$"　·　局部令冷却 {wait} 秒":"　·　可下令");
            if(KeepVolley)selectionDetail.text="已瞄准"+FormationName(markedBand.Squad.Id)+"　·　保持无需发令，也可点其他敌队改令";
            attackButton.GetComponentInChildren<Text>().text=KeepVolley?"保持瞄准":volleySelection?"改点突击":"突击目标";
            holdButton.interactable=fallBackButton.interactable=wait==0 && !sim.InPursuit && pending==null;
            attackButton.interactable=KeepVolley || (wait==0 && markedBand!=null && pending==null);
        }

        void ShowOrderHistory(Text text,int step){
            receiptIndex=(receiptIndex+step+commandHistory.Count)%commandHistory.Count;
            text.text=$"军令回看 {receiptIndex+1}/{commandHistory.Count}　›\n"+commandHistory[receiptIndex].Message;
        }

        void SendSelection(CommandType type){
            RefreshSelection();
            if(type==CommandType.Charge && KeepVolley){ClearSelection();return;}
            if(selectedBand==null || pending!=null || sim.Tick+1<sim.LocalReadyAt(BattleSide.Player) ||
                (type==CommandType.Charge && markedBand==null))return;
            var target=type==CommandType.Charge?markedBand.Squad.Id:null;
            SubmitOrder(type,null,selectedBand.Squad.Id,target);
            ClearSelection();
        }

        void FollowOrder(BattleTickResult result){
            if(pending!=null){
                var response=result.Events.FirstOrDefault(e=>(e.Type=="Accepted" || e.Type=="Rejected") &&
                    e.ContributingCommandIds.Contains(pending.Id));
                if(response!=null){
                    var subject=pending.SquadId==null?"全军":FormationName(pending.SquadId);
                    string action=pending.Type switch {
                        CommandType.Charge=>sim.InPursuit?"追捕":"突击", CommandType.Hold=>"坚守",CommandType.FallBack=>"回撤",
                        CommandType.DeployReserve=>"增援",CommandType.EnterWoodland=>"入林",CommandType.Feint=>"疑兵",
                        CommandType.Rally=>"击鼓",CommandType.Breakthrough=>"破阵",CommandType.EndPursuit=>"收兵",
                        _=>pending.Stance switch {Stance.Assault=>"强攻",Stance.Flank=>"侧翼包抄",Stance.Withdraw=>"撤退",_=>"稳守"}
                    };
                    string message=$"第 {sim.Tick} 秒　{subject} {action}"+
                        (pending.TargetSquadId==null?"":" → "+FormationName(pending.TargetSquadId));
                    message+=response.Type=="Rejected"?"　未受理 · "+response.Reason:"　已领命";
                    displayedReceipt=new OrderReceipt{Order=pending,Message=message};
                    commandHistory.Add(displayedReceipt);
                    receipt.text=message;
                    if(response.Type=="Accepted" && pending.Type==CommandType.Charge && !sim.InPursuit)
                        awaitingHit.Add(displayedReceipt);
                }
            }
            for(int i=awaitingHit.Count-1;i>=0;i--){
                var item=awaitingHit[i];var order=item.Order;
                if(sim.Tick<=order.Tick)continue;
                var actor=bands[order.SquadId].Squad;
                string note=null;
                if(sim.IsExecuting(actor,order.Id)){
                    foreach(var hit in sim.LastImpacts){
                        if(hit.Source!=actor.Id || hit.Kind==ImpactKind.Stone)continue;
                        note=$"第 {sim.Tick} 秒实际命中 {FormationName(hit.Target)}，减员 {hit.Lost}";break;
                    }
                }else note="本令期间未造成整数减员";
                if(note==null && (sim.InPursuit || sim.Complete || !actor.Active))note="接战结束，未造成整数减员";
                if(note==null)continue;
                item.Message=$"第 {order.Tick} 秒　{FormationName(actor.Id)} 突击 {FormationName(order.TargetSquadId)}　·　"+note;
                if(displayedReceipt==item)receipt.text=item.Message;
                awaitingHit.RemoveAt(i);
            }
        }
    }
}
