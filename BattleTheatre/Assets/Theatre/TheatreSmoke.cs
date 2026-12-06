using System;
using System.Collections;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using WarringStates.BattleCore.FieldBattle;

namespace Hexi
{
    public sealed partial class Theatre
    {
        static void Check(bool ok,string step){
            if(ok)return;
            Debug.LogError("Theatre smoke failed: "+step);Application.Quit(2);throw new InvalidOperationException(step);
        }
        void Press(Transform root,string title){
            var button=root.GetComponentsInChildren<Button>().Single(b=>b.GetComponentInChildren<Text>().text==title);
            Click(button);
        }
        void Click(Button button){
            var evt=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left};
            ExecuteEvents.Execute(button.gameObject,evt,ExecuteEvents.pointerClickHandler);
        }
        void Drag(GameObject handle,Vector2 to){
            var e=new PointerEventData(EventSystem.current){position=RectTransformUtility.WorldToScreenPoint(null,handle.transform.position)};
            ExecuteEvents.Execute(handle,e,ExecuteEvents.beginDragHandler);e.position=to;
            ExecuteEvents.Execute(handle,e,ExecuteEvents.dragHandler);ExecuteEvents.Execute(handle,e,ExecuteEvents.endDragHandler);
        }
        IEnumerator CaptureRun(){
            yield return new WaitForSecondsRealtime(.6f);
            Press(briefPanel.transform,"更换军师");Check(!scouted && !ambush.text.Contains("一千"),"concealed reserve");
            Press(briefPanel.transform,"更换军师");yield return Capture("01-敌情简报");shotBrief=true;
            Press(briefPanel.transform,"点兵布阵   →");yield return null;
            Press(deploymentPanel,"鸣鼓开战");Check(!started,"formation required");
            Press(deploymentPanel,"鹤翼阵");Press(deploymentPanel,"减编");
            Click(cards[1].transform.parent.GetComponent<Button>());Press(deploymentPanel,"增编");
            var dest=RectTransformUtility.WorldToScreenPoint(null,cells[0,2].TransformPoint(cells[0,2].rect.center));
            Drag(cards[0].transform.parent.gameObject,dest);
            var origin=eye.WorldToScreenPoint(bands[draft[0].Id].Position);
            Drag(headingHandle.gameObject,(Vector2)origin+GroundOffset(1,1).normalized*130);
            Check(draft[0].Column==0&&draft[0].Row==2&&draft[0].FacingOctant==1,"drop and facing");
            Check(draft.Sum(s=>s.Soldiers)==stock.Limit,"muster limit");
            yield return null;yield return Capture("04-战前布阵");
            Press(deploymentPanel,"鸣鼓开战");Check(started,"start from valid plan");
            Press(hud.transform,"打开军令");Press(orderPanel,"坚守");
            bool siege=false;speed=2;
            while(!sim.Complete){
                yield return null;
                if(!siege && volley.StoneVisible && visualTime>.6f){yield return Capture("05-投石车");siege=true;}
                if(!shotFight && volley.Airborne>=30){yield return Capture("02-盾墙箭雨与骑阵");shotFight=true;}
                if(!shotHighlight && focusUntil-visualTime>.35f){yield return Capture("03-高光");shotHighlight=true;}
                if(shotFight&&shotHighlight&&siege)speed=16;
            }
            Check(orders.Count==1,"record manual order");
            yield return Capture("06-战后军报");
            Check(film.Count>0 && featured.Length>0,"record highlights");
            var outcome=JsonConvert.SerializeObject(finished.Report());
            // Exercise both a selected highlight and the complete incident list.
            Press(resultSheet,"下一条");
            if(featured.Any(i=>film[i].Title=="万箭齐发"))
                while(film[clip].Title!="万箭齐发")Press(resultSheet,"下一条");
            Press(resultSheet,"查看集锦");yield return new WaitForSecondsRealtime(2.45f);
            yield return Capture("07-慢动作集锦");
            while(replaying)yield return null;
            Check(JsonConvert.SerializeObject(sim.Report())==outcome,"replay did not alter report");
            Press(resultSheet,switchList.text);Press(resultSheet,"下一条");Press(resultSheet,"查看集锦");
            yield return null;Press(replayStrip,"返回战报");
            bool unchanged=JsonConvert.SerializeObject(sim.Report())==outcome;
            Debug.Log($"THEATRE_COMPLETE briefing={shotBrief} dragAndHeading=true orderCount={orders.Count} formation={chosenShape} siege={siege} battlefield={shotFight} highlight={shotHighlight} moments={film.Count} resultUnchanged={unchanged} elapsed={sim.Tick}");
            Application.Quit(unchanged&&siege&&shotFight&&shotHighlight?0:2);
        }
    }
}
