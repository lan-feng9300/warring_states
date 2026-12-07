using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using WarringStates.CampaignCore;

public sealed partial class CampaignBoard
{
    sealed class TalentEntry
    {
        public string Id, Name, Gift, Rating;
        public bool Military;
        public General General;
    }
    const int TalentPageSize=4;
    int talentPage,talentFilter;
    bool promiseCommand;
    string careerKey;
    int careerPage;
    void OpenGeneral(string key){
        tab=3;insideCapital=false;panelOpen=false;ledgerOpen=false;talentFilter=2;
        promiseCommand=false;careerKey=null;
        var entries=VisibleTalents();
        int index=entries.FindIndex(t=>t.General?.Key==key);
        if(index>=0){talentId=entries[index].Id;talentPage=index/TalentPageSize;}
        Draw();
    }
    string talentId="Premier";

    List<TalentEntry> VisibleTalents(){
        var entries=new List<TalentEntry>();
        void AddGeneral(General g){
            entries.Add(new TalentEntry{Id=g.Origin==player?g.Role:g.Key,Name=g.Name,Rating=$"现{General.Stars(g.Skill)}★ 潜{General.Stars(g.Potential)}★",
                Gift=Campaign.Doctrine(g.Specialty),Military=true,General=g});
        }
        foreach(var p in cfg.Nations.First(n=>n.Id==player).Roster){
            var g=world.FindGeneral(player+"/"+p.Id);
            if(g!=null){
                if(g.Nation==player || g.HeldBy==player)AddGeneral(g);
                continue;
            }
            bool military=p.Id=="Commander";
            entries.Add(new TalentEntry{Id=p.Id,Name=p.Name,Rating="名册 "+p.Stars+"★",
                Gift=military?"统军":p.Id=="Premier"?"治政":names[p.Id],Military=military});
        }
        foreach(var g in world.Generals.Where(g=>g.Origin!=player && (g.Nation==player || g.HeldBy==player)))AddGeneral(g);
        return entries.Where(t=>talentFilter==0 || t.Military==(talentFilter==2)).ToList();
    }
    string HeldPost(string id)=>cfg.Officers.Keys.FirstOrDefault(key=>world.OfficeHolder(player,key)==id);
    string TalentStatus(TalentEntry t){
        if(t.General!=null){
            var g=t.General;
            if(g.HeldBy!="")return g.HeldBy==player?"待招降":"被俘于"+names[g.HeldBy];
            var army=world.Armies.Values.FirstOrDefault(a=>a.CommanderKey==g.Key);
            if(army!=null)return army.Id==player+"1"?"一军主将":"二军主将";
            if(g.Origin!=player)return "已归附";
        }
        if(t.Id=="Premier" && !world.YouthHired)return world.YouthCaptured?"被俘":"待招募";
        if(t.Military && world.Armies[player+"1"].Commander==t.Name)return "一军主将";
        var postId=HeldPost(t.Id);
        if(postId!=null)return "在任"+names[postId];
        return cfg.Officers.ContainsKey(t.Id)?"待任":"本国人才";
    }
    void TalentRoll(){
        Box("点将册",24,138,413,570,Field);
        Label(StateName(player)+"人才册",39,149,350,53,33,cream,true);
        var entries=VisibleTalents();
        string[] filters={"全部","文臣","武将"},ids={"All","Civil","Arms"};
        for(int i=0;i<filters.Length;i++){
            int index=i;
            Btn("talent"+ids[i],filters[i],40+i*121,218,113,39,()=>{
                talentFilter=index;talentPage=0;talentId=VisibleTalents().FirstOrDefault()?.Id;Draw();
            },talentFilter==i);
        }
        int pages=Math.Max(1,(entries.Count+TalentPageSize-1)/TalentPageSize);
        talentPage=Mathf.Clamp(talentPage,0,pages-1);
        var visible=entries.Skip(talentPage*TalentPageSize).Take(TalentPageSize).ToList();
        if(!visible.Any(t=>t.Id==talentId))talentId=visible.FirstOrDefault()?.Id;
        for(int i=0;i<visible.Count;i++){
            var t=visible[i];int y=271+88*i;bool active=t.Id==talentId;
            var row=Box(t.Name,40,y,374,78,active?Rgb(77,62,43):Rgb(45,57,51));
            Control("talent"+t.Id,row.GetComponent<UnityEngine.UI.Image>(),()=>{talentId=t.Id;promiseCommand=false;careerKey=null;Draw();},true);
            CourtPortrait(t.General?.Role??t.Id,54,y+12,52,t.General?.Origin);
            Label(t.Name,118,y+5,184,37,24,cream,true);
            Label(t.Rating,244,y+6,154,35,19,Gold,true,TextAnchor.MiddleRight);
            Label(t.Gift+"   ·   "+TalentStatus(t),118,y+40,276,31,18,Gold);
        }
        if(visible.Count==0)Label("暂无此类人才",50,300,320,50,23,cream);
        void TurnPage(int by){talentPage+=by;talentId=null;Draw();}
        Btn("talentPrev","上一页",40,642,101,42,()=>TurnPage(-1),false,talentPage>0);
        Label($"{entries.Count} 人   {talentPage+1}/{pages}",146,642,155,42,20,Gold,false,TextAnchor.MiddleCenter);
        Btn("talentNext","下一页",310,642,104,42,()=>TurnPage(1),false,talentPage+1<pages);
    }
    void TalentDetail(decimal[] forecast){
        var person=VisibleTalents().FirstOrDefault(t=>t.Id==talentId);
        if(person==null)return;
        if(person.Id=="Premier"){
            Academy(forecast);
            Btn("ledger","查看收支",1203,161,172,42,()=>{ledgerOpen=!ledgerOpen;Draw();});
            return;
        }
        if(person.General!=null && careerKey==person.General.Key){
            var g=person.General;
            Label(g.Name+" · 领兵生涯",490,228,840,53,32,Ink,true);
            int pages=Math.Max(1,(g.Milestones.Count+4)/5);
            careerPage=Mathf.Clamp(careerPage,0,pages-1);
            if(g.Milestones.Count==0)
                Label(string.IsNullOrEmpty(g.LastBattle)?"尚无战役记录":"最近一战　"+g.LastBattle,490,310,875,60,22,Muted);
            int line=0;
            foreach(var m in g.Milestones.Skip(careerPage*5).Take(5))
                Label($"第 {m.Turn} 旬　{m.Detail}",490,310+line++*50,875,45,23,Ink);
            Btn("careerPrev","上一页",490,609,145,46,()=>{careerPage--;Draw();},false,careerPage>0);
            Btn("careerNext","下一页",652,609,145,46,()=>{careerPage++;Draw();},false,careerPage+1<pages);
            Btn("careerBack","返回人物",1135,609,210,46,()=>{careerKey=null;Draw();});return;
        }
        CourtPortrait(person.General?.Role??person.Id,492,252,222,person.General?.Origin);
        Label(person.Name,745,246,580,70,43,Ink,true);
        Label(person.Gift+(person.General==null?"　"+person.Rating:""),748,327,570,49,27,Teal,true);
        Label(TalentStatus(person),748,395,560,54,22,Muted);
        if(person.General!=null){
            var g=person.General;
            string key=g.Key;
            Btn("career","生涯记录 · "+g.Battles+" 战",1146,165,216,43,()=>{careerKey=g.Key;careerPage=0;Draw();});
            Label($"当前 {General.Stars(g.Skill)}★　统军 {g.Skill:0.##}　　 潜力 {General.Stars(g.Potential)}★　上限 {g.Potential:0.##}",748,449,654,43,22,Ink);
            Label($"{Campaign.Doctrine(g.Specialty)} · 对应兵种开战阵型 +{world.FormationBonus(g):0.##}",748,494,649,42,21,Teal);
            if(g.HeldBy!=player)Label(g.LastBattle,491,552,908,40,20,Muted);
            if(g.HeldBy!=""){
                if(g.HeldBy!=player){
                    decimal price=world.SigningPrice(g);
                    Btn("settleGeneral",$"赎回 · {price:0} 银",748,616,290,48,()=>Act(w=>w.NegotiateGeneral(key),
                        g.Name+"已归队。","国库余额不足。"),true,world.Nations[player].Silver>=price);
                }else{
                    bool promise=promiseCommand && world.Armies[player+"1"].To=="";
                    void Offer(bool high,int x){
                        decimal cost=world.OfferPrice(g,high);int score=world.Willingness(g,high,promise);
                        Btn(high?"settleGeneral":"standardOffer",$"{(high?"厚礼":"薄礼")}{cost:0}银　{score}/{world.RequiredWillingness}",x,616,221,48,
                            ()=>Act(w=>w.NegotiateGeneral(key,high,promise),g.Name+(promise?"已归附并领一军。":"已归附。"),"意愿或国库不足。"),
                            high,score>=world.RequiredWillingness && world.Nations[player].Silver>=cost);
                    }
                    Offer(false,481);Offer(true,712);
                    Btn("promiseGeneral",promise?"授一军 · 已选":"授一军 · 未选",944,616,210,48,()=>{promiseCommand=!promise;Draw();},promise,
                        world.Armies[player+"1"].To=="");
                    Btn("releaseGeneral","礼遇放归",1168,616,188,48,()=>Act(w=>w.ReleaseGeneral(key),g.Name+"已获释。","俘将状态已变。"));
                    var incumbent=world.GeneralFor(world.Armies[player+"1"]);
                    string outgoing=incumbent==null?"代理主将":$"{incumbent.Name}（{Campaign.Doctrine(incumbent.Specialty)} {incumbent.Skill:0.##}/{incumbent.Potential:0}）";
                    Label("授一军将使"+outgoing+"卸任，"+g.Name+"（"+Campaign.Doctrine(g.Specialty)+$" {g.Skill:0.##}/{g.Potential:0}）接任。",491,536,903,44,19,Ink);
                    Label((promise?"已许职，招降成功即换将。":"未许职，单独招降保留现任主将。")+(world.Nations[g.Nation].IsEliminated?"故国已亡。":"故国尚存。")+"归附需 "+world.RequiredWillingness+" 点。",491,580,900,32,18,Ochre);
                }
            }else{
                int pos=0;
                foreach(var a in world.Armies.Values.Where(a=>a.Nation==player)){
                    string id=a.Id;string post=g.Origin==player?HeldPost(g.Role):null;
                    bool exchange=world.Armies.Values.Any(other=>other.Id!=id && other.CommanderKey==key);
                    string title=(post==null?"":"卸"+names[post]+" · ")+(exchange?"换领":"领")+(id==player+"1"?"一军":"二军");
                    Btn("lead"+id,title,490+pos++*235,616,222,48,()=>Act(w=>w.AppointGeneral(id,key),g.Name+"已领军。","驻军时可换将。"),false,
                        world.CanAppointGeneral(id,key));
                }
                if(g.Origin==player && g.Role=="Military" && world.OfficeHolder(player,"Military")=="Military")
                    Btn("staffVacate","卸任军政",982,616,210,48,()=>Act(w=>w.Vacate(player,"Military"),g.Name+"已卸任。","当前无法卸任。"));
                else if(g.Origin==player && g.Role=="Military")
                {
                    bool eligible=world.CanAppoint(player,"Military","Military");
                    bool leading=world.Armies.Values.Any(a=>a.CommanderKey==key);
                    Btn("staffAppoint",eligible?"任命军政":leading?"领军中 · 请先换将":"已有实职 · 先卸任",982,616,290,48,
                        ()=>Act(w=>w.Appoint(player,"Military","Military"),g.Name+"已就任军政。","当前无法任命。"),false,eligible);
                }
            }
            return;
        }
        if(person.Military){
            var unit=world.Armies[player+"1"];
            Label($"驻地 {unit.At}   ·   在役 {unit.Soldiers:N0} 人",748,455,570,55,22,Ink);
            return;
        }
        int skill=world.OfficerSkill(player,person.Id);
        Label("任职才干   "+skill,748,455,540,55,22,Ink);
        string job=person.Id;
        string held=HeldPost(job);
        if(held!=null){
            Btn("staffVacate","卸任"+names[held],748,548,266,50,()=>Act(w=>w.Vacate(player,held),person.Name+"已卸任。","当前无法卸任。"));
        }else{
            string holder=world.OfficeHolder(player,job);
            Btn("staffAppoint","任命"+names[job],748,548,266,50,()=>Act(w=>w.Appoint(player,job,job),person.Name+"已就任"+names[job]+"。","当前无法任命。"),true);
            if(holder!="")Label("将接替"+Candidate(holder),748,611,470,39,20,Ochre);
        }
    }
}
