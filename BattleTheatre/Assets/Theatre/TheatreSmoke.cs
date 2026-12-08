using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using WarringStates.BattleCore.FieldBattle;

namespace Hexi
{
    // Drive the player's mouse input module so occluded or off-screen buttons fail the test.
    public sealed class TheatreSmokeMouse : BaseInput
    {
        public Vector2 Position;
        public bool Down,Up;
        public override Vector2 mousePosition=>Position;
        public override bool mousePresent=>true;
        public override int touchCount=>0;
        public override bool GetMouseButtonDown(int button)=>button==0 && Down;
        public override bool GetMouseButtonUp(int button)=>button==0 && Up;
        public override bool GetMouseButton(int button)=>button==0 && Down;
    }

    public sealed partial class Theatre
    {
        TheatreSmokeMouse smokeMouse;
        static void Check(bool ok,string step){
            if(ok)return;
            Debug.LogError("Theatre smoke failed: "+step);Application.Quit(2);throw new InvalidOperationException(step);
        }
        void Press(Transform root,string title){
            var button=root.GetComponentsInChildren<Button>().Single(b=>b.GetComponentInChildren<Text>().text==title);
            Click(button);
        }
        void Click(Button button){
            Canvas.ForceUpdateCanvases();
            var rt=(RectTransform)button.transform;
            var module=EventSystem.current.GetComponent<StandaloneInputModule>();
            smokeMouse.Position=RectTransformUtility.WorldToScreenPoint(null,rt.TransformPoint(rt.rect.center));
            var point=smokeMouse.Position;
            Check(point.x>=0 && point.x<Screen.width && point.y>=0 && point.y<Screen.height,"button outside window: "+button.name);
            var ray=new PointerEventData(EventSystem.current){position=point};
            var hits=new List<RaycastResult>();
            EventSystem.current.RaycastAll(ray,hits);
            var top=hits.Count>0?hits[0].gameObject:null;
            Check(top!=null && top.GetComponentInParent<Button>()==button,
                $"{button.name} at {point} in {Screen.width}x{Screen.height} hit {top?.name??"nothing"} (depth {button.targetGraphic.depth}, relative {Display.RelativeMouseAt(point)})");
            bool delivered=false;
            void OnClick()=>delivered=true;
            button.onClick.AddListener(OnClick);
            smokeMouse.Down=true;module.Process();smokeMouse.Down=false;
            smokeMouse.Up=true;module.Process();smokeMouse.Up=false;
            button.onClick.RemoveListener(OnClick);
            Check(delivered,"mouse release missed "+button.name);
        }
        void Drag(GameObject handle,Vector2 to){
            var e=new PointerEventData(EventSystem.current){position=RectTransformUtility.WorldToScreenPoint(null,handle.transform.position)};
            ExecuteEvents.Execute(handle,e,ExecuteEvents.beginDragHandler);e.position=to;
            ExecuteEvents.Execute(handle,e,ExecuteEvents.dragHandler);ExecuteEvents.Execute(handle,e,ExecuteEvents.endDragHandler);
        }
        Texture2D CaptureFieldFrame(){
            if(!Application.isBatchMode)return ScreenCapture.CaptureScreenshotAsTexture();
            // A batch Player has no window backbuffer. Render its camera and UGUI into one texture.
            var ui=canvas.GetComponent<Canvas>();
            var mode=ui.renderMode;
            var uiCamera=ui.worldCamera;
            var plane=ui.planeDistance;
            var sort=ui.sortingOrder;
            var saved=eye.targetTexture;
            var active=RenderTexture.active;
            var target=RenderTexture.GetTemporary(1280,720,24);
            try{
                eye.targetTexture=target;
                ui.renderMode=RenderMode.ScreenSpaceCamera;ui.worldCamera=eye;ui.planeDistance=1;ui.sortingOrder=short.MaxValue;
                Canvas.ForceUpdateCanvases();
                RefreshSelection();
                eye.Render();
                RenderTexture.active=target;
                var frame=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
                frame.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
                frame.Apply();
                return frame;
            }finally{
                RenderTexture.active=active;eye.targetTexture=saved;
                ui.planeDistance=plane;ui.worldCamera=uiCamera;ui.renderMode=mode;ui.sortingOrder=sort;
                RenderTexture.ReleaseTemporary(target);
                Canvas.ForceUpdateCanvases();RefreshSelection();
            }
        }
        void TapBand(WarBand band){
            var point=eye.WorldToScreenPoint(band.Position+Vector2.up*.5f);
            var pointer=new PointerEventData(EventSystem.current){position=point};
            var hits=new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer,hits);
            Check(hits.Count>0 && hits[0].gameObject==pickSurface.gameObject,
                $"battlefield tap {band.Squad.Id} covered by {(hits.Count==0?"nothing":hits[0].gameObject.name)}");
            var module=EventSystem.current.GetComponent<StandaloneInputModule>();
            smokeMouse.Position=point;
            smokeMouse.Down=true;module.Process();smokeMouse.Down=false;
            smokeMouse.Up=true;module.Process();smokeMouse.Up=false;
        }

        IEnumerator TestFieldSelection(){
            yield return new WaitForEndOfFrame();
            TogglePause();
            var archer=bands["H4"];var enemy=bands["W0"];
            TapBand(archer);
            Check(selectedBand==archer && CommandSpeed==.2f && paused,"select formation under pause");
            yield return new WaitForEndOfFrame();
            Press(hud.transform,"高光特写 · 开");
            Check(!showHighlights,"highlight setting ignored");
            Press(hud.transform,"高光特写 · 关");
            ClearSelection();
            Check(selectedBand==null && pending==null && orders.Count==0 && CommandSpeed==speed,"cancel spent an order");
            TapBand(archer);
            Press(hud.transform,"敌军战况");
            yield return new WaitForEndOfFrame();
            Check(intelPanel.gameObject.activeSelf && selectedBand==archer && paused,"opening intel lost selection");
            Press(intelPanel,"收起");
            Check(!intelPanel.gameObject.activeSelf && selectedBand==archer,"closing intel lost selection");
            TapBand(enemy);
            Check(selectedBand==archer && markedBand==enemy && attackButton.interactable,"select visible enemy");
            Check(actorTag.text.Contains("韩弓一队") && targetTag.text.Contains("郑骑一队") &&
                FormationName("H5")=="韩弓二队","formation names on field");
            yield return new WaitForEndOfFrame();
            var dir=Environment.GetEnvironmentVariable("CAMPAIGN_SCREENSHOTS");
            if(!string.IsNullOrEmpty(dir)){
                System.IO.Directory.CreateDirectory(dir);
                var frame=CaptureFieldFrame();
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir,"field-selection.png"),frame.EncodeToPNG());Destroy(frame);
                yield return new WaitForEndOfFrame();
            }
            Press(selectionBar,"突击目标");
            Check(paused && pending?.SquadId=="H4" && pending.TargetSquadId=="W0" && selectedBand==null,"wrong queued order");
            var frozen=sim.Tick;
            yield return new WaitForSecondsRealtime(.3f);
            Check(sim.Tick==frozen && orders.Count==0,"queued order advanced the paused game");
            TogglePause();
            while(sim.Tick==frozen)yield return null;
            Check(orders.Count==1 && receipt.text.Contains("已领命"),"missing dated acceptance");
            TapBand(archer);TapBand(enemy);
            Check(!attackButton.interactable && selectionDetail.text.Contains("冷却"),"local cooldown not previewed");
            ClearSelection();
            while(sim.Tick<frozen+8 && !receipt.text.Contains("实际命中"))yield return null;
            Check(receipt.text.Contains("实际命中"),"ordinary attack missing from order receipt");
            Debug.Log("GATE3_PICK cancel/pause/cooldown passed; "+receipt.text);
        }

        void SaveFieldShot(string name){
            var dir=Environment.GetEnvironmentVariable("CAMPAIGN_SCREENSHOTS");
            if(string.IsNullOrEmpty(dir))return;
            var frame=CaptureFieldFrame();
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir,name+".png"),frame.EncodeToPNG());
            Destroy(frame);
        }

        IEnumerator TrialTargetOrder(string actor,string target){
            TapBand(bands[actor]);TapBand(bands[target]);
            yield return null;
            SaveFieldShot(sim.InPursuit?"追捕军令":"阵前军令");
            Press(selectionBar,"突击目标");
            Check(pending?.SquadId==actor && pending.TargetSquadId==target,"capture trial lost target");
        }

        IEnumerator CaptureCampaignMatch(){
            yield return new WaitForSecondsRealtime(.4f);
            var events=EventSystem.current;
            smokeMouse=events.gameObject.AddComponent<TheatreSmokeMouse>();
            events.GetComponent<StandaloneInputModule>().inputOverride=smokeMouse;
            Check(briefDetail.text.Contains(input.Enemy.CommanderId) && scout.text.Contains(input.Player.CommanderId) &&
                !briefPanel.GetComponentsInChildren<Button>().Any(b=>b.GetComponentInChildren<Text>().text=="更换军师") &&
                !scout.text.Contains("谋略"),"campaign briefing uses demonstration officers");
            var briefDir=Environment.GetEnvironmentVariable("CAMPAIGN_SCREENSHOTS");
            if(!string.IsNullOrEmpty(briefDir)){
                System.IO.Directory.CreateDirectory(briefDir);
                yield return new WaitForEndOfFrame();
                var brief=CaptureFieldFrame();
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(briefDir,"field-brief.png"),brief.EncodeToPNG());Destroy(brief);
                yield return new WaitForEndOfFrame();
            }
            Press(briefPanel.transform,"点兵布阵   →");yield return new WaitForEndOfFrame();
            bool captureTrial=Environment.GetCommandLineArgs().Contains("--gate4-capture") && input.Seed==1013;
            if(captureTrial){
                SaveFieldShot("简要布阵");
                Press(deploymentPanel,"锋矢阵");
                Press(deploymentPanel,"微调阵位");
                var layout=new[]{(5,1),(2,2),(0,3),(0,2),(1,3),(4,3),(3,1),(0,0)};
                foreach(int i in new[]{7,0,1,2,3,4,5,6}){
                    var (col,row)=layout[i];
                    Drag(cards[i].transform.parent.gameObject,RectTransformUtility.WorldToScreenPoint(null,
                        cells[col,row].TransformPoint(cells[col,row].rect.center)));
                }
                Check(draft.Select((sq,i)=>(sq.Column,sq.Row)==layout[i]).All(matches=>matches),"capture deployment");
            }
            Press(deploymentPanel,"鸣鼓开战");
            Check(!intelPanel.gameObject.activeSelf && weiCount.text.Contains("可见"),"opening intelligence blocks battlefield");
            if(Environment.GetCommandLineArgs().Contains("--shangcai-film")){
                var timer=System.Diagnostics.Stopwatch.StartNew();
                speed=12;keyMoments=false;
                bool shortChase=Environment.GetCommandLineArgs().Contains("--shangcai-capture");
                if(shortChase){yield return new WaitForEndOfFrame();Press(hud.transform,"包抄");}
                int chaseStart=-1;
                var clicked=false;bool cut=false,seen=false,chase=false;
                while(finished==null){
                    if(!clicked && friendlyWindow!=null && pending==null){
                        SaveFieldShot("02-opening");Click(strikeButton.GetComponentInParent<Button>());clicked=true;
                    }
                    if(!cut && heroStage!=null && heroAge>.16f){SaveFieldShot("03-hero");cut=true;}
                    if(sim.InPursuit && !chase){SaveFieldShot("04-pursuit");chase=true;chaseStart=sim.Tick;
                        if(sim.ExposedCommander(WarringStates.BattleCore.BattleSide.Player)!=null)Click(strikeButton.GetComponentInParent<Button>());
                    }
                    if(shortChase && chaseStart>=0 && sim.Tick==chaseStart+4 && pending==null)Press(hud.transform,"收兵");
                    yield return null;
                }
                yield return new WaitForSecondsRealtime(1);
                SaveFieldShot("05-mvp");
                var report=sim.Report();
                Debug.Log($"SHANGCAI_FIELD battle={input.BattleId} seed={input.Seed} decision={report.DecisionTick} ticks={sim.Tick} wall={timer.Elapsed.TotalSeconds:F2} cue={clicked} cut={cut} chase={chase} highlights="+
                    string.Join(",",report.Clips.GroupBy(c=>c.Event.Kind).Select(g=>g.Key+"="+g.Count()))+" guard="+report.Armies[1].CommanderFlight);
                Press(resultSheet,"战报与集锦");
                if(film.Count>0){
                    Press(resultSheet,"查看集锦");yield return new WaitForSecondsRealtime(2.2f);
                    SaveFieldShot("06-replay");Press(replayStrip,"返回战报");seen=true;yield return new WaitForEndOfFrame();
                }
                Check(seen && clicked && cut,"director verification");
                if(shortChase)Check(report.Armies[1].CommanderFlight==FlightFate.Captured,"Cai commander capture");
                Press(resultSheet,"结算并返回地图");yield break;
            }
            if(Environment.GetCommandLineArgs().Contains("--gate4-smoke")){
                yield return new WaitForEndOfFrame();
                TogglePause();Press(hud.transform,"强攻");
                string key=CampaignMatch.Current.Id.Replace('/','-');
                bool pursued=false;int pursuitStart=-1;
                while(!sim.Complete){
                    var guard=sim.ExposedCommander(WarringStates.BattleCore.BattleSide.Player);
                    if(sim.InPursuit && pursuitStart<0)pursuitStart=sim.Tick;
                    if(captureTrial && sim.Tick==12)yield return TrialTargetOrder("H6","W2");
                    else if(captureTrial && sim.InPursuit && sim.Tick==pursuitStart+3){
                        Press(hud.transform,"收兵");
                    }else if(captureTrial && guard!=null && !pursued && pending==null){
                        yield return TrialTargetOrder("H6",guard.Id);pursued=true;
                    }else if(!captureTrial && !pursued && guard!=null && pending==null){
                        OpenTacticalCue(false);
                        pursued=pending!=null;
                    }
                    Advance();StepVisuals(1,1);UpdateHud();
                    yield return null;
                }
                yield return new WaitForEndOfFrame();
                Press(resultSheet,"战报与集锦");
                string reward=CampaignMatch.Current.Rewards(sim.Report());
                var visible=string.Join("\n",resultSheet.GetComponentsInChildren<Text>().Select(t=>t.text));
                Check(reward.Split('\n').All(line=>visible.Contains(line)),"career reward absent from report");
                Debug.Log("GATE4_REPORT "+key+" "+reward);
                if(!string.IsNullOrEmpty(briefDir)){
                    var shot=CaptureFieldFrame();
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(briefDir,key+"-战后.png"),shot.EncodeToPNG());Destroy(shot);
                    yield return new WaitForEndOfFrame();
                }
                var match=CampaignMatch.Current;
                if(captureTrial){
                    Check(film[clip].Title=="帅旗被俘" && film[clip].Victim==input.Enemy.CommanderGuardId,"missing commander highlight");
                    var before=JsonConvert.SerializeObject(sim.Report());
                    Press(resultSheet,"查看集锦");
                    yield return new WaitForSecondsRealtime(2.8f);
                    SaveFieldShot("擒将集锦");
                    Press(replayStrip,"返回战报");
                    yield return new WaitForEndOfFrame();
                    Check(before==JsonConvert.SerializeObject(sim.Report()),"highlight changed settlement");
                }
                if(input.Seed==1013 && captureTrial)Press(resultSheet,"结算 · 劝降"+match.Enemy.Commander);
                else if(input.Seed!=1019)Press(resultSheet,"结算 · 查看"+match.Player.Commander);
                else Press(resultSheet,"结算并返回地图");
                var destination=match.ReviewKey;
                var settled=match.Result;
                Press(resultSheet,"结算并返回地图");
                Check(match.ReviewKey==destination && ReferenceEquals(settled,match.Result),"double result action changed settlement");
                yield break;
            }
            if(Environment.GetCommandLineArgs().Contains("--gate3-smoke"))yield return TestFieldSelection();
            if(Environment.GetCommandLineArgs().Contains("--gate2-smoke")){
                while(friendlyWindow==null && !sim.Complete && sim.Tick<40){Advance();UpdateHud();yield return null;}
                Check(friendlyWindow!=null,"no player opportunity before contact");
                var screenshots=Environment.GetEnvironmentVariable("CAMPAIGN_SCREENSHOTS");
                if(!string.IsNullOrEmpty(screenshots)){
                    System.IO.Directory.CreateDirectory(screenshots);
                    yield return new WaitForEndOfFrame();
                    var frame=CaptureFieldFrame();
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(screenshots,"field-opportunity.png"),frame.EncodeToPNG());
                    Destroy(frame);
                }
                var opportunity=friendlyWindow;
                Check(opportunity.Remaining>0 && friendlyCue.text.Contains(FormationName(opportunity.TargetId)),"live opening target");
                if(Environment.GetCommandLineArgs().Contains("--keep-aim")){
                    Check(pending==null && orders.Count==0,"passive opening spent an order");
                }else{
                    Click(friendlyCue.GetComponentInParent<Button>());
                    Check(pending?.Type==opportunity.Recommended && pending.TargetSquadId==opportunity.TargetId,"one-touch opportunity");
                }
                Advance();UpdateHud();
                Debug.Log($"GATE2_CUE {opportunity.Actor.Id} → {opportunity.Target.Id} {opportunity.Action} orders={orders.Count}");
                yield return null;
            }
            if(Environment.GetCommandLineArgs().Contains("--gate1-smoke")){
                yield return new WaitForEndOfFrame();
                Check(stanceStatus.text.Contains("稳守") && strikeButton.isActiveAndEnabled,"default stance on HUD");
                Press(hud.transform,"强攻");
                Check(pending?.Stance==WarringStates.BattleCore.Stance.Assault,"HUD did not queue assault");
            }
            TogglePause();
            var pausedTick=sim.Tick;
            yield return new WaitForSecondsRealtime(1.15f);
            Check(sim.Tick==pausedTick,"paused scheduler advanced");
            TogglePause();
            foreach(float rate in new[]{.5f,1f,2f}){
                speed=rate;
                int next=sim.Tick+1;
                while(sim.Tick<next)yield return null;
                if(Environment.GetCommandLineArgs().Contains("--gate1-smoke") && rate==.5f){
                    Check(stanceStatus.text.Contains("强攻") && stanceStatus.text.Contains("冷却") &&
                        !stanceButtons[0].interactable,"accepted stance or cooldown missing from HUD");
                    Press(hud.transform,"撤退");
                    Check(withdrawLabel.text=="确认撤退" && pending==null,"first retreat click sent an order");
                    ResetWithdraw();
                    Debug.Log("HUD_STANCE 稳守 → 强攻；冷却生效；撤退首次点击未发令");
                }
                var reference=new FieldBattleSimulation(rules,input);
                while(reference.Tick<sim.Tick)reference.Advance(OrdersAt(reference.Tick+1));
                Check(reference.RandomState==sim.RandomState && reference.Squads.Zip(sim.Squads,(a,b)=>
                    a.Soldiers==b.Soldiers && a.X==b.X && a.Y==b.Y && a.Morale==b.Morale && a.Energy==b.Energy && a.Formation==b.Formation).All(v=>v),
                    "speed diverged "+rate);
            }
            Debug.Log("GATE1_CLOCK paused/0.5/1/2 passed");
            var dir=Environment.GetEnvironmentVariable("CAMPAIGN_SCREENSHOTS");
            bool savedField=false;
            while(!sim.Complete){
                if(!savedField && sim.Tick>=24 && !string.IsNullOrEmpty(dir)){
                    yield return new WaitForEndOfFrame();
                    var frame=CaptureFieldFrame();
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir,"field-contact.png"),frame.EncodeToPNG());
                    Destroy(frame);savedField=true;
                }
                for(int i=0;i<8 && !sim.Complete;i++){Advance();StepVisuals(1,1);}
                yield return null;
            }
            if(!string.IsNullOrEmpty(dir)){
                yield return new WaitForEndOfFrame();
                var shot=CaptureFieldFrame();
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir,"field-result.png"),shot.EncodeToPNG());Destroy(shot);
            }
            Debug.Log($"CAMPAIGN_FIELD id={input.BattleId} player={input.Player.CommanderId} enemy={input.Enemy.CommanderId} outcome={sim.Report().Outcome}");
            Press(resultSheet,"战报与集锦");
            if(Environment.GetCommandLineArgs().Contains("--gate3-smoke")){
                var history=resultSheet.GetComponentsInChildren<Button>().Single(b=>b.GetComponentInChildren<Text>().text.StartsWith("军令回看"));
                var label=history.GetComponentInChildren<Text>();
                Check(label.text.Contains("韩弓一队 突击 郑骑一队") && label.text.Contains("实际命中 郑骑一队"),"result lost formation names");
                Click(history);
                Check(label.text.Contains("强攻") && label.text.Contains("已领命"),"result lost stance order");
                Debug.Log("GATE3_HISTORY "+label.text);
            }
            if(Environment.GetCommandLineArgs().Contains("--gate2-smoke")){
                bool keep=Environment.GetCommandLineArgs().Contains("--keep-aim");
                var claims=orders.Where(o=>o.Type==WarringStates.BattleCore.CommandType.ExploitOpening).ToArray();
                Check(keep?claims.Length==0:claims.Length==1 && sim.Report().Clips.Any(c=>c.Event.CommandId==claims[0].Id),
                    "opening attribution disagrees with actual input");
            }
            Press(resultSheet,"结算并返回地图");
        }
        IEnumerator CaptureRun(){
            yield return new WaitForSecondsRealtime(.6f);
            var events=EventSystem.current;
            smokeMouse=events.gameObject.AddComponent<TheatreSmokeMouse>();
            events.GetComponent<StandaloneInputModule>().inputOverride=smokeMouse;
            if(Environment.GetCommandLineArgs().Contains("--theatre-quickstart")){
                Press(briefPanel.transform,"更换军师");
                Press(briefPanel.transform,"点兵布阵   →");yield return new WaitForEndOfFrame();
                Check(intelTotals.text.Contains("9,000") && enemyNumbers[3].text=="3,000" && intelTitle.text.Contains("已探明"),"unseen cavalry excluded from deployment");
                Check(preparing && chosenShape==ArmyFormation.CraneWing,"deployment has a starting formation");
                Press(deploymentPanel,"鸣鼓开战");yield return new WaitForSecondsRealtime(1.2f);
                Check(started && !preparing && hud.activeSelf && sim.Tick>=2,"default mouse click starts a running battle");
                Debug.Log($"THEATRE_QUICKSTART resolution={Screen.width}x{Screen.height} formation={input.Player.Shape} tick={sim.Tick}");
                Application.Quit(0);yield break;
            }
            Press(briefPanel.transform,"更换军师");Check(!scouted && !ambush.text.Contains("一千"),"concealed reserve");
            Press(briefPanel.transform,"更换军师");yield return Capture("01-敌情简报");shotBrief=true;
            Press(briefPanel.transform,"点兵布阵   →");yield return new WaitForEndOfFrame();
            Check(ownNumbers.All(n=>n.transform.position.y>intelTitle.transform.position.y),"player roster above enemy briefing");
            Check(intelTotals.text.Contains("10,000") && enemyNumbers[2].text=="3,900" && enemyShares[2].text=="39%" &&
                enemyNumbers[3].text=="4,000" && enemyNumbers[4].text=="100" && ownNumbers[1].text=="2,550","scouted comparison counts artillery separately");
            Press(deploymentPanel,"微调阵位");
            Press(deploymentPanel,"方圆阵");Check(chosenShape==ArmyFormation.Ring,"change preset");
            Press(deploymentPanel,"鹤翼阵");Press(deploymentPanel,"减编");
            Click(cards[1].transform.parent.GetComponent<Button>());Press(deploymentPanel,"增编");
            Check(ownNumbers[1].text=="2,650" && enemyNumbers[2].text=="3,900" && selectedDoctrine.text.Contains("50%"),"comparison follows muster and selected unit");
            var dest=RectTransformUtility.WorldToScreenPoint(null,cells[0,2].TransformPoint(cells[0,2].rect.center));
            Drag(cards[0].transform.parent.gameObject,dest);
            var origin=eye.WorldToScreenPoint(bands[draft[0].Id].Position);
            Drag(headingHandle.gameObject,(Vector2)origin+GroundOffset(1,1).normalized*130);
            Check(draft[0].Column==0&&draft[0].Row==2&&draft[0].FacingOctant==1,"drop and facing");
            Check(draft.Sum(s=>s.Soldiers)==stock.Limit,"muster limit");
            yield return null;yield return Capture("04-战前布阵");
            Press(deploymentPanel,"鸣鼓开战");Check(started,"start from valid plan");yield return new WaitForEndOfFrame();
            Check(!intelPanel.gameObject.activeSelf,"detailed roster open at start");
            Press(hud.transform,"敌军战况");yield return Capture("11-开战敌军战况");
            Check(intelTitle.text.Contains("在场可见") && intelPanel.gameObject.activeInHierarchy &&
                enemyNumbers.Sum(n=>int.Parse(n.text,System.Globalization.NumberStyles.AllowThousands))==VisibleEnemy().Sum(s=>s.Soldiers),"live visible force matches targetable squads");
            Press(intelPanel,"收起");Check(!intelPanel.gameObject.activeSelf,"collapse intelligence");
            Press(hud.transform,"敌军战况");Check(intelPanel.gameObject.activeInHierarchy,"reopen intelligence");
            Press(hud.transform,"敌军战况");
            yield return TrialTargetOrder("H6","W2");
            Check(pending!=null && pending.Type==WarringStates.BattleCore.CommandType.Charge && bands[pending.SquadId].Squad.Unit==WarringStates.BattleCore.UnitType.Cavalry &&
                bands[pending.TargetSquadId].Squad.Unit==WarringStates.BattleCore.UnitType.Archer,"dispatch a cavalry charge from infantry selection");
            bool siege=false,arrowLoss=false,stoneLoss=false,chargeShot=false;speed=2;
            while(!sim.Complete){
                yield return null;
                if(!chargeShot && bands.Values.Any(b=>b.Squad.Side==WarringStates.BattleCore.BattleSide.Player && b.Squad.DirectedCharge && b.Squad.Y>23 && b.LastDust>visualTime-.09f) && slice>.45f){
                    yield return Capture("13-骑队冲锋");chargeShot=true;
                }
                if(!siege && volley.StoneVisible && visualTime>.6f){yield return Capture("05-投石车");siege=true;}
                if(!shotFight && volley.Airborne>=30){yield return Capture("02-盾墙箭雨与骑阵");shotFight=true;}
                if(!shotHighlight && focusUntil-visualTime>.35f){yield return Capture("03-高光");shotHighlight=true;}
                if(!arrowLoss && fallen.HasArrow && damage.Any(n=>n.Kind==ImpactKind.Arrow)){
                    yield return Capture("08-箭雨伤亡");arrowLoss=true;
                }
                if(!stoneLoss && fallen.HasStone && damage.Any(n=>n.Kind==ImpactKind.Stone)){
                    yield return Capture("09-砲击伤亡");stoneLoss=true;
                }
                if(chargeShot&&shotFight&&shotHighlight&&siege&&arrowLoss&&stoneLoss)speed=16;
            }
            Check(arrowLoss && stoneLoss,"both weapons produced visible casualties");
            Check(film.Any(m=>m.Title=="骑兵冲阵" && m.TrackedSquad=="H6"),"player cavalry reached contact");
            Check(chargeShot && orders.Count==1,"visible gallop and recorded cavalry order");
            yield return Capture("06-战后军报");
            Check(film.Count>0 && featured.Length>0,"record highlights");
            var outcome=JsonConvert.SerializeObject(finished.Report());
            // Exercise both a selected highlight and the complete incident list.
            if(!showAll)Press(resultSheet,switchList.text);
            while(film[clip].Title!="万箭齐发")Press(resultSheet,"下一条");
            Press(resultSheet,"查看集锦");yield return new WaitForSecondsRealtime(3.53f);
            Check(fallen.HasArrow && damage.Any(n=>n.Kind==ImpactKind.Arrow),"replay restores arrow casualties");
            yield return Capture("07-慢动作集锦");
            while(replaying)yield return null;
            yield return new WaitForEndOfFrame();
            Check(JsonConvert.SerializeObject(sim.Report())==outcome,"replay did not alter report");
            if(!showAll)Press(resultSheet,switchList.text);
            for(int i=0;i<film.Count && film[clip].Title!="砲石落阵";i++)Press(resultSheet,"下一条");
            Check(film[clip].Title=="砲石落阵","select a siege impact");
            Press(resultSheet,"查看集锦");yield return new WaitForSecondsRealtime(2.75f);
            Check(fallen.HasStone && damage.Any(n=>n.Kind==ImpactKind.Stone),"replay restores siege casualties");
            yield return Capture("10-砲击伤亡回放");Press(replayStrip,"返回战报");
            bool unchanged=JsonConvert.SerializeObject(sim.Report())==outcome;
            Debug.Log($"THEATRE_COMPLETE briefing={shotBrief} dragAndHeading=true orderCount={orders.Count} formation={chosenShape} siege={siege} battlefield={shotFight} highlight={shotHighlight} moments={film.Count} resultUnchanged={unchanged} elapsed={sim.Tick}");
            Application.Quit(unchanged&&siege&&shotFight&&shotHighlight?0:2);
        }
    }
}
