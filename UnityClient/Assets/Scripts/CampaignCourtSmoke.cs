using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using WarringStates.CampaignCore;

public sealed partial class CampaignBoard
{
    void CaptureCourt(string name){
        var dir=Environment.GetEnvironmentVariable("CAMPAIGN_SCREENSHOTS");
        if(string.IsNullOrEmpty(dir))return;
        var camera=Camera.allCameras.First(c=>c.gameObject.scene==gameObject.scene);
        var target=RenderTexture.GetTemporary(1280,720,24);
        var original=camera.targetTexture;var active=RenderTexture.active;
        var scale=page.localScale;var mode=canvas.renderMode;var previous=canvas.worldCamera;
        try{
            camera.targetTexture=target;
            canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;
            page.localScale=Vector3.one*(target.width/1440f);
            Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=target;
            var frame=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            frame.ReadPixels(new Rect(0,0,target.width,target.height),0,0);frame.Apply();
            File.WriteAllBytes(Path.Combine(dir,name+".png"),frame.EncodeToPNG());Destroy(frame);
        }finally{
            camera.targetTexture=original;RenderTexture.active=active;
            canvas.worldCamera=previous;canvas.renderMode=mode;page.localScale=scale;
            RenderTexture.ReleaseTemporary(target);Canvas.ForceUpdateCanvases();
        }
    }
    IEnumerator VerifyShangcai(){
        var timer=System.Diagnostics.Stopwatch.StartNew();
        choosingCountry=false;army="Han1";selected="上蔡";tab=0;
        Act(w=>w.Dispatch("Han1","上蔡"),"韩国出征上蔡","行军失败");
        while(world.Turn<12 && world.Cities["上蔡"].Owner!=player && world.Armies[army].To!=""){
            StartCoroutine(PlayTurns(1));
            while(resolvingField){
                if(captiveCard!=null){
                    yield return null;CaptureCourt("07-captive");
                    var g=world.FindGeneral(captiveCard);
                    var before=world.Nations[player].Silver;var price=world.OfferPrice(g,true);
                    var offer=buttons["rich"];
                    if(offer.interactable){
                        offer.onClick.Invoke();
                        if(g.Nation!=player || g.HeldBy!="" || before-world.Nations[player].Silver!=price)
                            throw new InvalidOperationException("俘将入册或扣款异常");
                        Debug.Log($"SHANGCAI_JOIN commander={g.Name} price={price} nation={g.Nation}");
                    }else buttons["later"].onClick.Invoke();
                }
                yield return null;
            }
        }
        world.Audit();
        yield return new WaitForSecondsRealtime(.7f);
        CaptureCourt("08-territory");
        Debug.Log($"SHANGCAI_RETURN owner={world.Cities["上蔡"].Owner} eliminated={world.Nations["Cai"].IsEliminated} fields={completedFields} turn={world.Turn} wall={timer.Elapsed.TotalSeconds:F2}");
        Application.Quit(world.Cities["上蔡"].Owner==player && completedFields>0?0:2);
    }
    IEnumerator TrialFieldCourt(){
        void Require(bool valid,string reason){
            if(valid)return;
            Debug.LogError("GATE4_TRIAL "+reason);Application.Quit(2);throw new InvalidOperationException(reason);
        }
        IEnumerator Click(string id){
            yield return new WaitForEndOfFrame();
            Require(buttons.TryGetValue(id,out var button) && button.interactable,"不可操作 "+id);
            var target=(RectTransform)button.transform;
            Canvas.ForceUpdateCanvases();
            var pointer=new PointerEventData(EventSystem.current){
                position=RectTransformUtility.WorldToScreenPoint(null,target.TransformPoint(target.rect.center))};
            var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(pointer,hits);
            Require(hits.Count>0 && hits[0].gameObject==button.gameObject,"按钮被遮挡 "+id);
            ExecuteEvents.Execute(button.gameObject,pointer,ExecuteEvents.pointerClickHandler);
        }
        IEnumerator Inspect(General g){
            yield return Click("tab3");yield return Click("talentArms");
            string key="talent"+(g.Origin==player?g.Role:g.Key);
            while(!buttons.ContainsKey(key) && buttons["talentNext"].interactable)yield return Click("talentNext");
            yield return Click(key);
        }
        var unit=world.Armies[player+"1"];
        var original=world.GeneralFor(unit);
        var alternate=world.FindGeneral(player+"/Military");
        General recruited=null;
        int observed=0;
        while(completedFields<3 && world.Turn<54){
            if(unit.To==""){
                var destination=world.Armies.Values.Where(a=>a.Nation!=player && a.Soldiers>0 && a.To=="")
                    .Select(a=>new{a.At,Distance=world.RouteTo(unit.Id,a.At).Length,a.Soldiers})
                    .Where(c=>c.Distance>0).OrderBy(c=>c.Distance).ThenBy(c=>c.Soldiers).FirstOrDefault();
                if(destination!=null){
                    string site=destination.At;
                    Act(w=>w.Dispatch(unit.Id,site),"试天下诸将","");
                }
            }
            yield return PlayTurns(1);
            if(completedFields==observed)continue;
            observed=completedFields;
            world.Audit();
            if(observed==1 || observed==2){
                var person=VisibleTalents().SingleOrDefault(t=>t.Id==talentId);
                var expected=observed==1 && Environment.GetCommandLineArgs().Contains("--gate4-capture")?
                    world.FindGeneral("Zheng/Commander"):world.GeneralFor(unit);
                Require(tab==3 && person?.General==expected && expected.Battles==1,"战报直达或战次重复");
            }
            if(observed==2){
                Require(buttons.ContainsKey("staffAppoint") && !buttons["staffAppoint"].interactable,"在任领军仍可任军政");
                yield return new WaitForEndOfFrame();CaptureCourt("领军任职");
            }
            var captive=world.Generals.FirstOrDefault(g=>g.HeldBy==player);
            if(captive!=null && world.Nations[player].Silver>=world.OfferPrice(captive,true) && world.Willingness(captive,true,false)>=world.RequiredWillingness){
                yield return Click("promiseGeneral");
                Require(promiseCommand,"许职预览未打开");yield return new WaitForEndOfFrame();CaptureCourt("许职预览");
                yield return Click("promiseGeneral");
                yield return new WaitForEndOfFrame();
                CaptureCourt("招降");
                var silver=world.Nations[player].Silver;var price=world.OfferPrice(captive,true);
                yield return Click("settleGeneral");
                Require(silver-world.Nations[player].Silver==price,"招降银两未过账");
                if(recruited==null)recruited=captive;
                Debug.Log($"GATE4_SIGN {captive.Name}　银 {silver} → {silver-price}");
                Require(captive.Nation==player && captive.HeldBy=="","招降没有入册");
            }
            if(unit.To=="" && observed<3){
                var next=observed==1?alternate:recruited??original;
                if(next.HeldBy=="" && unit.CommanderKey!=next.Key){
                    yield return Inspect(next);yield return Click("lead"+unit.Id);
                    Require(unit.CommanderKey==next.Key,"换将没有生效");
                }
            }
            Debug.Log("GATE4_WORLD 第 "+observed+" 战　"+original.LastBattle+"　"+alternate.LastBattle+"　下战主将 "+unit.Commander);
        }
        Require(completedFields>=3 && original.Battles>0 && alternate.Battles>0 && world.OfficeHolder(player,"Military")!="Military",
            "三战、轮换或卸任失败");
        if(Environment.GetCommandLineArgs().Contains("--gate4-capture")){
            Require(recruited!=null && recruited.Battles>=2 && world.GeneralFor(unit)==recruited,"降将未实际统领第三战");
        }
        yield return Inspect(alternate);
        yield return new WaitForEndOfFrame();
        CaptureCourt("三战名册");
        Require(buttons["staffAppoint"].interactable,"卸任后无法就任军政");
        yield return Click("staffAppoint");Require(world.OfficeHolder(player,"Military")=="Military","卸任后任命失败");
        var biography=recruited??original;
        yield return Inspect(biography);yield return Click("career");yield return new WaitForEndOfFrame();
        if(recruited!=null)Require(biography.Milestones.Any(m=>m.Kind=="capture") && biography.Milestones.Any(m=>m.Kind=="join") &&
            biography.Milestones.Any(m=>m.Nation==player && m.Kind=="debut"),"降将生涯不完整");
        CaptureCourt("人物生涯");
        Debug.Log($"GATE4_COMPLETE {completedFields} 战　{original.Name} {original.Skill}　{alternate.Name} {alternate.Skill}");
        Application.Quit(0);
    }

}
