using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using WarringStates.CampaignCore;

// Layout is specified in a 1440 x 810 logical viewport; the canvas fits inside the device safe area.
public sealed partial class CampaignBoard : MonoBehaviour
{
    static readonly Color Ink=Rgb(34,41,37), Paper=Rgb(233,226,205), Field=Rgb(22,33,32),
        Teal=Rgb(37,99,91), Muted=Rgb(83,99,98), White=Color.white, Ochre=Rgb(146,78,30), Gold=Rgb(222,187,117), Red=Rgb(151,61,46);
    static Color Rgb(byte r,byte g,byte b)=>new Color32(r,g,b,255);
    readonly string[] tabs={"地图","内政","军团","人才","纪要","疆域"};
    readonly Dictionary<string,string> names=new Dictionary<string,string>{
        {"Premier","相国"},{"Agriculture","农政"},{"Treasury","财政"},{"Military","军政"},{"Education","育才"},
        {"Rest","休养生息"},{"Trade","兴商富国"},{"Talent","广纳贤才"},{"Arms","富国强兵"},{"Balanced","均衡"}};
    readonly Dictionary<string,Vector2> nodes=new Dictionary<string,Vector2>();
    readonly List<Func<Campaign,bool>> history=new List<Func<Campaign,bool>>();
    readonly Dictionary<string,Button> buttons=new Dictionary<string,Button>();
    Campaign world; CampaignConfig cfg; Canvas canvas; RectTransform page; Font font;
    int tab=5; bool ledgerOpen; string selected="新郑", army="", message="", post="Premier";
    decimal[] prior; bool showChange; Rect lastSafe;
    string Candidate(string id)=>cfg.Nations.First(n=>n.Id==player).Roster.First(p=>p.Id==id).Name;
    static string Delta(decimal v)=>v.ToString("+0.0;-0.0;0.0");
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Launch(){
        if(Environment.GetCommandLineArgs().Contains("--hero-preview")){
            UnityEngine.SceneManagement.SceneManager.LoadScene("Field");return;
        }
        if(FindAnyObjectByType<CampaignBoard>()==null)new GameObject("韩国经营台").AddComponent<CampaignBoard>();
    }
    void Start(){
        Application.targetFrameRate=30;Application.runInBackground=true;
        new GameObject("Camera").AddComponent<Camera>().backgroundColor=Ink;
        var c=new GameObject("Canvas",typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
        canvas=c.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;
        var scaler=c.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ConstantPixelSize;
        if(EventSystem.current==null)new GameObject("Input",typeof(EventSystem),typeof(StandaloneInputModule));
        font=Font.CreateDynamicFontFromOSFont(new[]{"PingFang SC","Hiragino Sans GB","Heiti SC","Noto Sans CJK SC","Microsoft YaHei","Arial"},24);
        cfg=JsonConvert.DeserializeObject<CampaignConfig>(Resources.Load<TextAsset>("campaign_v01").text);
        JsonConvert.DeserializeObject<RealmScenario>(Resources.Load<TextAsset>("realms29").text).Apply(cfg);
        portraitSlots=JsonConvert.DeserializeObject<Dictionary<string,Dictionary<string,int>>>(Resources.Load<TextAsset>("FieldArt/portrait-slots").text);
        foreach(var n in cfg.Nations)names[n.Id]=n.Name;
        foreach(var site in cfg.Cities){nodes.Add(site.Id,new Vector2(site.X,site.Y));names[site.Id]=site.Id;}
        world=new Campaign(cfg,1011,player);

        Draw();
        if(Environment.GetCommandLineArgs().Contains("--gate1-xinzheng")){
            choosingCountry=false;army="Han1";selected="新郑";tab=0;
            Act(c=>c.Dispatch("Han1","新郑"),"韩一军出征新郑","无法出征");
            if(Environment.GetCommandLineArgs().Contains("--gate4-smoke"))StartCoroutine(TrialFieldCourt());
            else Advance(3);
            return;
        }
        if(Environment.GetCommandLineArgs().Contains("--shangcai-film")){
            StartCoroutine(VerifyShangcai());return;
        }
        bool realms=Environment.GetCommandLineArgs().Contains("--capture-realms");
        bool minor=Environment.GetCommandLineArgs().Contains("--capture-minor");
        bool construction=Environment.GetCommandLineArgs().Contains("--capture-construction");
        if(minor || realms || construction || Environment.GetCommandLineArgs().Contains("--capture-campaign"))StartCoroutine(CaptureFlow(construction,realms,minor));
    }
    void Update(){if(canvas!=null && lastSafe!=Screen.safeArea) Draw();}
    decimal[] cachedForecast; int forecastActions=-1;
    decimal[] Forecast(){
        // Replay player decisions on an isolated world. Forecast and actuals use the same AI and CloseMonth.
        if(cachedForecast!=null && forecastActions==history.Count)return cachedForecast;
        var copy=new Campaign(cfg,1011,player);
        foreach(var action in history)action(copy);
        var start=copy.Ledger.Count;
        int month=copy.Month;
        do {copy.AdvanceTurn();} while(copy.Month==month);
        var rows=copy.Ledger.Skip(start).Where(r=>r.Nation==player).ToArray();
        decimal tax=0, quota=world.MonthlyLevyLimit(player);
        for(int i=1;i<3;i++){quota+=copy.MonthlyLevyLimit(player);for(int j=0;j<3;j++)copy.AdvanceTurn();}
        tax=copy.Ledger.Skip(start).Where(e=>e.Nation==player && e.Reason.StartsWith("产出/")).Sum(e=>e.Silver);
        forecastActions=history.Count;
        return cachedForecast=new[]{rows.Sum(r=>Math.Max(0,r.Silver)),-rows.Sum(r=>Math.Min(0,r.Silver)),
            rows.Sum(r=>r.Silver),rows.Sum(r=>Math.Max(0,r.Grain)),-rows.Sum(r=>Math.Min(0,r.Grain)),rows.Sum(r=>r.Grain),tax,quota};
    }
    void Act(Func<Campaign,bool> action,string ok,string fail,Func<string> feedback=null){
        if(world.Month>=18){message="本局已满 18 个月，可查看纪要。";Draw();return;}
        var baseline=Forecast();var before=Stocks();
        int notices=world.Eliminations.Count;
        if(action(world)){history.Add(action);prior=baseline;showChange=true;message=feedback?.Invoke()??ok;}
        else {message=fail;showChange=false;}
        if(world.Eliminations.Count>notices){
            news=string.Join("　",world.Eliminations.Skip(notices).Select(e=>StateName(e.former)+"为"+StateName(e.victor)+"所灭"));
            newsUntil=Time.unscaledTime+6;
        }
        Draw();Payout(before);
    }
    RectTransform Rect(string name,float x,float y,float w,float h,Transform parent=null){
        var rt=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>(); rt.SetParent(parent??page,false);
        rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(0,1);rt.anchoredPosition=new Vector2(x,-y);rt.sizeDelta=new Vector2(w,h);return rt;
    }
    RectTransform Box(string name,float x,float y,float w,float h,Color color){
        var r=Rect(name,x,y,w,h);var im=r.gameObject.AddComponent<Image>();im.color=color;im.raycastTarget=false;return r;
    }
    Text Label(string value,float x,float y,float w,float h,int size,Color color,bool bold=false,TextAnchor anchor=TextAnchor.MiddleLeft){
        var t=Rect(value,x,y,w,h).gameObject.AddComponent<Text>();t.font=font;t.text=value;t.fontSize=size;t.color=color;
        t.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;t.alignment=anchor;t.raycastTarget=false;t.verticalOverflow=VerticalWrapMode.Truncate;return t;
    }
    void Btn(string id,string title,float x,float y,float w,float h,Action click,bool active=false,bool enabled=true){
        var im=Paint(active?"lacquer":"wood",x,y,w,h);
        Control(id,im,click,enabled);
        Label(title,x+5,y-1,w-10,h,20,enabled?cream:Rgb(210,202,187),active,TextAnchor.MiddleCenter);
    }
    void Draw(){
        if(page!=null){page.gameObject.SetActive(false);Destroy(page.gameObject);} buttons.Clear();
        lastSafe=Screen.safeArea;
        var r=Rect("Viewport",0,0,1440,810,canvas.transform);
        float scale=Math.Min(lastSafe.width/1440,lastSafe.height/810);
        r.anchorMax=r.anchorMin=new Vector2(.5f,.5f);r.pivot=new Vector2(.5f,.5f);
        r.anchoredPosition=lastSafe.center-new Vector2(Screen.width,Screen.height)/2;r.localScale=Vector3.one*scale;page=r;
        Box("背景",0,0,1440,810,Field);
        if(captiveCard!=null && world.FindGeneral(captiveCard) is General captive && captive.HeldBy!=""){
            CaptiveDisposition(captive);return;
        }
        if(choosingCountry){ChooseCountry();return;}
        Box("国印",26,16,52,52,Red);Label(names[player],26,15,52,52,35,Paper,true,TextAnchor.MiddleCenter);
        Label("战国",94,7,166,64,42,Paper,true);
        Label($"{names[player]}国   /   第 {world.Month/12+1} 年   {world.Month%12+1} 月{new[]{"上","中","下"}[world.Turn%3]}旬",236,16,440,53,24,Gold);
        var n=world.Nations[player];
        ResourceHUD(0,"◈","库银",n.Silver);ResourceHUD(1,"禾","粮储",n.Grain);ResourceHUD(2,"♥","民心",n.Stability);
        Box("金线",24,82,1392,2,Gold);
        var f=Forecast();decimal grainRun=f[5]<0?n.Grain/-f[5]:decimal.MaxValue, cashRun=f[2]<0?n.Silver/-f[2]:decimal.MaxValue;
        var span=Math.Min(grainRun,cashRun);string risk=span<1000?$"{(grainRun<=cashRun?"粮草":"库银")}按当前净耗可维持 {span:0.0} 个月":"粮饷均有结余";
        var threat=world.Armies.Values.FirstOrDefault(a=>a.Nation!=player && a.To!="" && world.Cities[a.To].Owner==player);
        if(n.Grain==0 || n.Silver==0){span=0;risk=n.Grain==0?"粮仓已空，未获供养的部队会复员":"国库已空，俸饷与训练受限";}
        if(threat!=null)risk=$"{names[threat.Nation]}军趋近{names[threat.To]}，预计 {threat.Remaining} 旬抵达";
        var level=threat!=null || span<2?"危险":span<6?"留意":"平稳";
        Label($"{level}   ·   {risk}",28,87,950,40,20,level=="危险"?Rgb(255,148,121):level=="留意"?Gold:Rgb(156,209,165),true);
        Label($"第 {Math.Min(world.Month/3+1,6)} 季     营造中 {n.ActiveProjects.Count}/{Campaign.ProjectLimit}",1004,87,400,40,20,Gold,false,TextAnchor.MiddleRight);
        if(insideCapital)CapitalHome();
        else if(tab==0)Map();
        else if(tab==5) NationalTerritory();
        else{
            if(tab==3 && !ledgerOpen)TalentRoll();
            else Ledger(f);
            Box("案牍",452,138,962,570,Paper);
            Label(tab==3?"人物列传":tabs[tab],478,149,780,62,35,Ink,true);
            if(tab==1)Offices();else if(tab==2)ArmyPanel();else if(tab==3)TalentDetail(f);else Report();
        }
        if(Time.unscaledTime<newsUntil)ShowNews();
        Label(message,28,706,1078,34,19,Gold);
        for(int i=0;i<tabs.Length;i++){
            int t=i,slot=i==5?0:i+1;float x=24+slot*96;
            var plate=Box(tabs[t],x,749,92,48,tab==t?Rgb(62,74,62):Rgb(36,47,44));
            Control("tab"+t,plate.GetComponent<Image>(),()=>{tab=t;panelOpen=false;insideCapital=false;ledgerOpen=false;Draw();},true);
            if(tab==t)Box("金线",x+6,793,80,3,Gold);
            Label(tabs[t],x,748,92,45,22,tab==t?cream:Rgb(192,194,174),tab==t,TextAnchor.MiddleCenter);
        }
        int left=3-world.Turn%3;
        TimeOrder("turn","下一旬",left==1?"下月上旬 · 月结":left==3?"至本月中旬":"至本月下旬",630,211,()=>Advance(1),true);
        TimeOrder("month","结算本月",left==1?"同下一旬":"连进 "+left+" 旬",851,247,()=>Advance(left),false);
        CommanderCard();
    }
    void TimeOrder(string id,string title,string detail,float x,float width,Action action,bool primary){
        var plate=Paint(primary?"lacquer":"wood",x,744,width,56);
        Control(id,plate,action,world.Month<18);
        Label(title,x+8,746,width-16,30,22,cream,true,TextAnchor.MiddleCenter);
        Label(detail,x+8,774,width-16,20,16,Gold,false,TextAnchor.MiddleCenter);
    }
    void Ledger(decimal[] f){
        Box("月账",24,138,403,570,Paper);
        Label("下月收支",50,157,345,58,33,Ink,true);
        for(int group=0;group<2;group++){
            int y=242+group*200;
            Label(group==0?"国库 · 银":"粮储 · 粮",50,y,340,36,23,Teal,true);
            for(int j=0;j<3;j++){
                int i=group*3+j,row=y+42+j*39;
                Label(new[]{"收入","支出","结余"}[j],50,row,80,34,20,Muted);
                Label(f[i].ToString("0.0"),135,row,130,34,22,Ink,j==2,TextAnchor.MiddleRight);
                if(showChange)Label(Delta(f[i]-prior[i]),270,row,130,34,19,Muted,false,TextAnchor.MiddleRight);
            }
        }
        if(tab==3)Btn("portrait","返回名册",52,644,190,44,()=>{ledgerOpen=false;Draw();});
    }
    void CommitTurns(Func<Campaign,bool> advance,string fieldResult){
        var n=world.Nations[player];int month=world.Month;
        decimal silver=n.Silver,grain=n.Grain;
        var unit=world.Armies[army];string destination=unit.To;
        var projects=n.ActiveProjects.Select(p=>(p.Site,p.Landmark,level:p.Landmark.HasValue?n.CapitalLandmarks[p.Landmark.Value]:world.Cities[p.Site].CityLevel)).ToArray();
        var owners=world.Cities.ToDictionary(k=>k.Key,k=>k.Value.Owner);
        Act(advance,"","",()=>{
            foreach(var entry in owners.Where(k=>k.Value!=player && world.Cities[k.Key].Owner==player)){
                conquestCity=entry.Key;
                conquestSeal=world.Nations[entry.Value].IsEliminated?"灭"+names[entry.Value]+" · 开疆":"克 "+entry.Key;
                tab=5;panelOpen=false;insideCapital=false;
            }
            var notes=new List<string>();
            if(month!=world.Month)notes.Add($"{month%12+1} 月已结  ·  库银 {Delta(n.Silver-silver)}   粮储 {Delta(n.Grain-grain)}");
            else notes.Add($"{month%12+1} 月{new[]{"上","中","下"}[world.Turn%3]}旬");
            if(unit.To!="")notes.Add(unit.Remaining==0?"正在围攻"+unit.To:$"向{unit.To}行军，余 {unit.Remaining} 旬");
            else if(destination!="" && unit.At==destination)notes.Add("已抵达"+destination);
            foreach(var p in projects){
                var c=world.Cities[p.Site];
                if(c.Owner!=player)continue;
                int level=p.Landmark.HasValue?n.CapitalLandmarks[p.Landmark.Value]:c.CityLevel;
                if(level>p.level)notes.Add((p.Landmark.HasValue?LandmarkName(p.Landmark.Value):p.Site)+"升至 "+level+" 级");
            }
            if(fieldResult!="")notes.Insert(0,fieldResult);
            return string.Join("　／　",notes);
        });
    }
    void Offices(){
        Label("五职任命",478,224,420,41,26,Ink,true);
        int i=0;foreach(var key in cfg.Officers.Keys){
            string k=key;Btn("post"+k,names[k],478+i++*178,281,165,44,()=>{post=k;Draw();},post==k);
        }
        string holder=world.OfficeHolder(player,post);
        Label(names[post]+"  /  "+(holder==""?"空缺，选择拟任人选":Candidate(holder)+"在任"),478,334,885,36,21,Muted);
        i=0;foreach(var key in cfg.Officers.Keys){
            string person=key,job=post;Btn("appoint"+key,Candidate(key),478+i++*178,385,165,47,()=>{
                Act(w=>w.Appoint(player,job,person),"任命已生效，税收与动员额度已更新。","该人已有实职或无法就任。");
            },false,world.CanAppoint(player,post,key));
        }
        Btn("vacate","卸任",478,449,128,43,()=>{string job=post;Act(w=>w.Vacate(player,job),"已卸任。","该岗位已空缺。");});
        Quarter(Forecast(),614,445);
        Label("年度国策   /   "+names[world.Nations[player].Policy],478,517,800,43,26,Ink,true);
        Label("年初确认后锁定全年。选择即更新账本。",478,566,870,36,20,Muted);
        i=0;foreach(var key in cfg.Policies.Keys){
            string policy=key;Btn("policy"+key,names[key],478+i++*178,623,165,49,()=>Act(w=>w.SelectPolicy(player,policy),"国策已锁定，差额已计入下月预测。","本年已锁定或已过年初。"),world.Nations[player].Policy==policy,world.Turn%36==0 && world.Nations[player].PolicyYear!=world.Month/12);
        }
    }
    void ArmyPanel(){
        Label("在役与休整",478,228,890,49,29,Ink,true);
        int i=0;foreach(var a in world.Armies.Values.Where(a=>a.Nation==player)){
            string id=a.Id;int y=305+i++*135;
            Label($"{(id==player+"1"?"一军":"二军")} {a.Commander}   {a.Soldiers:N0} 人    训练 {a.Training:0}    精力 {a.Energy}    伤兵 {world.Injuries.Where(q=>q.Army==id).Sum(q=>q.Count)}",480,y,890,40,23,Ink);
            Btn("levy"+id,"征兵",480,y+48,130,45,()=>Act(w=>w.Recruit(id,w.MonthlyLevyLimit(player))>0,"已从生产人口动员。","本月已动员、余额不足或部队在途。"));
            Btn("release"+id,"复员",623,y+48,130,45,()=>Act(w=>w.Demobilize(id,cfg.Rules.LevyLimit)>0,"已转回生产人口。","当前无法复员。"));
        }
        bool on=world.Nations[player].Train;
        Btn("train",on?"停止训练":"支付训练预算",480,604,216,50,()=>Act(w=>{w.SetTraining(player,!on);return true;},"训练预算已更新。",""),on);
    }
    void Quarter(decimal[] f,float x,float y){
        for(int k=0;k<2;k++){
            decimal change=showChange?f[6+k]-prior[6+k]:0;
            string caption=k==0?"季度税收":"季度动员上限 / 每军";
            Label(caption,x+k*378,y,360,28,18,Muted);
            Label($"{f[6+k]:N0}   "+(change!=0?Delta(change):""),x+k*378,y+28,360,33,24,
                change>0?Rgb(17,120,60):change<0?Ochre:Ink,true);
        }
    }
    void Academy(decimal[] f){
        var a=world.Academy;
        bool appointed=world.OfficeHolder(player,"Premier")=="Premier";
        CourtPortrait("Premier",481,225,222);
        Label($"{a.Name}   ·   {a.Stars} 星     {a.PupilAge+world.Month/12} 岁   /   "+(world.YouthCaptured?"被俘":appointed?"在任相国":"待任相国"),734,217,654,44,30,Ink,true);
        Label($"治政 {world.YouthSkill:0.0}   /   上限 {a.Potential:0}      可提升 {a.Potential-world.YouthSkill:0.0}",734,270,654,40,22,Teal,true);
        Label("治政走势预测   ·   按当前培养安排、俸禄充足估算",734,313,654,32,19,Muted);
        DrawSkillForecast();
        Quarter(f,478,470);
        Btn("genius","任命相国",478,558,176,49,()=>Act(w=>w.Appoint(player,"Premier","Premier"),world.Academy.Name+"就任，绿色数字为本次任命带来的季度增量。","当前无法任命。"),true,world.YouthHired && !appointed);
        bool next=!world.Mentoring;
        Btn("guide",next?"安排指导":"暂停指导",672,558,176,49,()=>Act(w=>w.GuideYouth(next),"指导安排已更新。","导师条件不足。"),false,world.YouthHired);
        Label("守住"+Seat+"，失守会使"+world.Academy.Name+"被俘。",478,632,905,46,21,Ochre,true);
    }
    void DrawSkillForecast(){
        const int left=776, top=365, width=542, height=56, horizon=18;
        var chart=Rect("治政成长折线",left,top,width,height).gameObject.AddComponent<MapStrokes>();
        chart.raycastTarget=false;
        var academy=world.Academy;
        decimal range=Math.Max(1m,academy.Potential-academy.PupilSkill);
        Vector2 previous=default;
        chart.Add(new Vector2(0,height),new Vector2(width,height),1,Muted);
        for(int month=0;month<=horizon;month++){
            decimal skill=world.ProjectedSkill(month,world.Mentoring);
            var point=new Vector2(width*month/(float)horizon,height*(1-Mathf.Clamp01((float)((skill-academy.PupilSkill)/range))));
            if(month>0)chart.Add(previous,point,3,Teal);
            previous=point;
            if(month%6!=0)continue;
            float x=left+point.x,y=top+point.y;
            Box("取样点",x-4,y-4,8,8,Teal);
            Label(skill.ToString("0.0"),x-50,y-29,100,25,18,Ink,true,TextAnchor.MiddleCenter);
            Label(month==0?"当前":month+" 月后",x-56,429,112,28,18,Muted,false,TextAnchor.MiddleCenter);
        }
    }
    void Report(){
        Label("本季实账",478,224,920,48,29,Ink,true);
        var rows=world.Ledger.Where(e=>e.Nation==player && e.Turn>Math.Max(0,world.Turn-9)).ToArray();
        Label($"最近九旬    净银 {Delta(rows.Sum(e=>e.Silver))}     净粮 {Delta(rows.Sum(e=>e.Grain))}",478,287,900,45,23,Teal);
        var annual=world.Ledger.Where(e=>e.Nation==player && e.Turn<=36).ToArray();
        Label(world.Month>=12?$"首年结算    银 {Delta(annual.Sum(e=>e.Silver))}    粮 {Delta(annual.Sum(e=>e.Grain))}":"年度报告将在第十二个月关账后生成。",478,350,900,46,23,Ink);
        Label("最近流水",478,424,900,42,23,Ink,true);
        int i=0;foreach(var e in world.Ledger.Where(e=>e.Nation==player).Reverse().Take(5))
            Label($"第 {e.Turn} 旬     {e.Reason}     银 {Delta(e.Silver)}     粮 {Delta(e.Grain)}",478,471+i++*39,900,35,20,Muted);
    }
    IEnumerator CaptureFlow(bool construction,bool realms,bool minor){
        string dir=Environment.GetEnvironmentVariable("CAMPAIGN_SCREENSHOTS");
        if(string.IsNullOrEmpty(dir))yield break;
        Directory.CreateDirectory(dir);
        var steps=minor?new[]{"pickYiqu","startCountry","tab0","node义渠","wardPalace","buildPalace","blankCity","returnCapital","tab3","talentArms"}:realms?new[]{"pickQin","land义渠","pickHan","startCountry","tab0","node新郑","cityIntel","preview","country","annex","closeMap","node大梁","cityIntel","annex","closeMap","node安邑","cityIntel","annex","closeMap","node洛邑","cityIntel","annex","closeMap","node上蔡","cityIntel","annex","closeMap","node阳翟","wardPalace","blankCity","returnCapital"}:construction?new[]{"pickHan","startCountry","tab5","capitalCity","wardImperialRoad","buildImperialRoad","tab5","holdingLabel宜阳","returnCity","tab0","node宜阳","expand宜阳","month","month","month","tab5","enterCapital","wardImperialRoad"}:new[]{"pickHan","startCountry","tab3","talentNext","talentEducation","talentCivil","talentTreasury","staffVacate","staffAppoint","talentArms","openGenius","genius","tab1","policyTrade","tab0","node新郑","cityIntel","march","land睢阳","marchTurn","month"};
        foreach(string step in steps){
            yield return new WaitForSeconds(.15f);
            var target=buttons[step]; Canvas.ForceUpdateCanvases();
            var rt=(RectTransform)target.transform;
            var pointer=new PointerEventData(EventSystem.current){position=RectTransformUtility.WorldToScreenPoint(null,rt.TransformPoint(step=="blankCity"?new Vector2(420,-40):rt.rect.center))};
            var hits=new List<RaycastResult>();
            if(step.StartsWith("land",StringComparison.Ordinal)){
                var shape=target.GetComponent<TerritoryShape>();
                foreach(var vertex in shape.Vertices){
                    var at=Vector2.Lerp(shape.Center,vertex,.68f);
                    pointer.position=RectTransformUtility.WorldToScreenPoint(null,rt.TransformPoint(new Vector2(at.x,-at.y)));
                    hits.Clear();EventSystem.current.RaycastAll(pointer,hits);
                    if(hits.Count>0 && hits[0].gameObject==target.gameObject)break;
                }
            }else EventSystem.current.RaycastAll(pointer,hits);
            if(hits.Count==0 || hits[0].gameObject!=target.gameObject || !target.interactable)throw new InvalidOperationException("Unreachable UI control: "+step);
            var expected=step=="month"?Forecast():null;
            decimal silver=world.Nations[player].Silver, grain=world.Nations[player].Grain;
            int beforeFields=completedFields;
            ExecuteEvents.Execute(target.gameObject,pointer,ExecuteEvents.pointerClickHandler);
            while(resolvingField)yield return null;
            if(step=="land睢阳" && (selected!="睢阳" || world.Armies[army].To!="新郑" || !buttons.ContainsKey("marchTurn") || buttons.ContainsKey("march")))
                throw new InvalidOperationException("Busy army offered a second attack");
            if(step=="marchTurn" && (selected!="新郑" || world.Turn!=1 || world.Armies[army].Remaining!=2))
                throw new InvalidOperationException("March action did not advance towards the ordered city");
            if(step=="staffAppoint" && world.OfficeHolder(player,"Treasury")!="Treasury")
                throw new InvalidOperationException("Roster appointment did not update the office");
            if(step=="talentArms" && (VisibleTalents().Any(t=>!t.Military) || VisibleTalents().Count==0))
                throw new InvalidOperationException("Military roster filter failed");
            if(realms && step=="annex" && selected=="大梁" &&
                (world.Nations["Wei"].IsEliminated || world.Nations["Wei"].CapitalCityId!="安邑"))
                throw new InvalidOperationException("Wei lost its remaining seat");
            if(expected!=null && completedFields==beforeFields && (world.Nations[player].Silver-silver!=expected[2] || world.Nations[player].Grain-grain!=expected[5]))
                throw new InvalidOperationException("Preview and posted balance differ");
            yield return new WaitForSeconds(.28f);
            yield return new WaitForEndOfFrame();
            if(minor || realms || (construction && (step=="holdingLabel宜阳" || step=="expand宜阳" || step=="capitalCity" || step=="enterCapital" || step=="tab5")) || step=="land睢阳" || step=="march" || step=="tab3" || step=="talentArms" || step=="staffAppoint" || step=="genius" || step=="policyTrade" || step=="node新郑" || step=="month"){
                var image=ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(dir,(realms?world.Eliminations.Count+"-":construction?"construction-":"")+step+".png"),image.EncodeToPNG());Destroy(image);
            }
        }
        if(minor){
            if(world.PlayerNation!="Yiqu" || FlagSite!="义渠" || world.Nations[player].ActiveProjects.Count!=1 || world.Nations[player].Silver!=20 || insideCapital)
                throw new InvalidOperationException("Minor nation opening failed");
            Debug.Log("MINOR_FLOW player=Yiqu seat=义渠 treasury=20 project=1");Application.Quit();yield break;
        }
        if(realms){
            if(world.ActiveNations.Count()!=25 || !world.Nations["Zhou"].IsEliminated || !world.Nations["Cai"].IsEliminated || !world.Nations["Zheng"].IsEliminated || !world.Nations["Wei"].IsEliminated || insideCapital)throw new InvalidOperationException("Realm smoke failed");
            Debug.Log("REALMS_FLOW active=25 annexed=5 panorama=pass");Application.Quit();yield break;
        }
        if(construction){
            if(world.Cities["宜阳"].CityLevel!=2 || world.Nations[player].CapitalLandmarks[Landmark.ImperialRoad]!=2)throw new InvalidOperationException("Construction smoke did not complete both sites");
            Debug.Log("CONSTRUCTION_FLOW gate=2 imperialRoad=2");Application.Quit();yield break;
        }
        if(completedFields!=1 || tab!=0 || selected!="新郑" || world.Month!=1 || world.Cities["新郑"].Owner!=(lastFieldWinner=="Han1"?player:"Zheng") || world.Nations[player].Policy!="Trade")throw new InvalidOperationException("Unexpected smoke result");
        Debug.Log($"CAMPAIGN_FLOW battles={completedFields} month={world.Month} farm={world.Cities["新郑"].Owner} policy={world.Nations[player].Policy}");
        Application.Quit();
    }
}
