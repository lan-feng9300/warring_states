using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class CampaignBoard
{
    sealed class TalentEntry
    {
        public string Id, Name, Gift, Rating;
        public bool Military;
    }
    const int TalentPageSize=4;
    int talentPage,talentFilter;
    string talentId="Premier";

    List<TalentEntry> VisibleTalents(){
        var entries=new List<TalentEntry>();
        foreach(var p in cfg.Nations.First(n=>n.Id==player).Roster){
            bool military=p.Id=="Commander";
            entries.Add(new TalentEntry{Id=p.Id,Name=p.Name,Rating=p.Stars+"星",
                Gift=military?"统军":p.Id=="Premier"?"治政":names[p.Id],Military=military});
        }
        return entries.Where(t=>talentFilter==0 || t.Military==(talentFilter==2)).ToList();
    }
    string HeldPost(string id)=>cfg.Officers.Keys.FirstOrDefault(key=>world.OfficeHolder(player,key)==id);
    string TalentStatus(TalentEntry t){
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
            Control("talent"+t.Id,row.GetComponent<UnityEngine.UI.Image>(),()=>{talentId=t.Id;Draw();},true);
            CourtPortrait(t.Id,54,y+12,52);
            Label(t.Name,118,y+5,184,37,24,cream,true);
            Label(t.Rating,302,y+6,96,35,20,Gold,true,TextAnchor.MiddleRight);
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
        CourtPortrait(person.Id,492,252,222);
        Label(person.Name,745,246,580,70,43,Ink,true);
        Label(person.Gift+"    "+person.Rating,748,327,570,49,27,Teal,true);
        Label(TalentStatus(person),748,395,560,54,22,Muted);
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
