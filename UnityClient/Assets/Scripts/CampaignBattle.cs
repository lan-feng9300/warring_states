using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hexi;
using UnityEngine;
using UnityEngine.SceneManagement;
using WarringStates.CampaignCore;
using WarringStates.BattleCore;
using WarringStates.BattleCore.FieldBattle;

public sealed partial class CampaignBoard
{
    // Suspend a scratch copy at first contact. Only a completed sequence is committed to the live world.
    sealed class FieldContact : Exception
    {
        public Army Attacker,Defender;
        public string Key,Site;
    }
    bool resolvingField;
    int completedFields;
    string lastFieldWinner;
    void Advance(int steps){
        if(!resolvingField && world.Month<18)StartCoroutine(PlayTurns(steps));
    }
    IEnumerator PlayTurns(int steps){
        resolvingField=true;
        var reports=new Dictionary<string,CampaignFieldResult>();
        string lastResult="",reviewKey=null;
        bool RunTurns(Campaign state){
            for(int i=0;i<steps;i++){
                state.AdvanceTurn((attacker,defender,kind)=>{
                    string key=state.Turn+"/"+kind+"/"+attacker.Id+"/"+defender.Id;
                    if(reports.TryGetValue(key,out var settled))return settled;
                    throw new FieldContact{Key=key,Site=attacker.To,Attacker=attacker,Defender=defender};
                });
            }
            return true;
        }
        try{
            var captives=new List<string>();
            while(true){
                var scratch=new Campaign(cfg,1011,player);
                foreach(var action in history)action(scratch);
                FieldContact contact;
                try{RunTurns(scratch);break;}catch(FieldContact next){contact=next;}
                bool attacking=contact.Attacker.Nation==player;
                var ours=attacking?contact.Attacker:contact.Defender;
                var theirs=attacking?contact.Defender:contact.Attacker;
                var match=new CampaignMatch{Id=contact.Key,Site=contact.Site,Seed=(uint)(1011+scratch.Turn),
                    Player=ToField(scratch,ours),Enemy=ToField(scratch,theirs)};
                match.Rewards=r=>RewardPreview(scratch,ours,theirs,match.Player,r);
                match.Promoted=(r,side)=>{
                    var unit=side==BattleSide.Player?ours:theirs;var g=scratch.GeneralFor(unit);
                    return g!=null && General.Stars(g.Skill+scratch.FieldGrowth(g,Deeds(scratch,unit,r,side)))>General.Stars(g.Skill);
                };
                yield return EnterField(match);
                var report=match.Result;
                reviewKey=match.ReviewKey;
                if(!match.SkipCeremony){
                    foreach(var a in report.Armies.Where(a=>a.CommanderFlight==FlightFate.Captured)){
                        var key=a.Side==BattleSide.Player?match.Player.GeneralKey:match.Enemy.GeneralKey;
                        if(key!="")captives.Add(key);
                    }
                }
                FieldLosses Losses(BattleSide side){
                    var rows=report.Armies.Single(a=>a.Side==side).Squads;
                    return new FieldLosses{Initial=rows.Sum(s=>s.Initial),Returned=rows.Sum(s=>s.Returned),
                        Dead=rows.Sum(s=>s.Dead),Light=rows.Sum(s=>s.LightWounded),Heavy=rows.Sum(s=>s.HeavyWounded),
                        Captured=rows.Sum(s=>s.Captured),Escaped=rows.Sum(s=>s.Escaped)};
                }
                var friendly=Losses(BattleSide.Player);var hostile=Losses(BattleSide.Enemy);
                string winner=report.Outcome==BattleOutcome.Draw?"":report.Outcome==BattleOutcome.PlayerVictory?ours.Id:theirs.Id;
                reports.Add(contact.Key,new CampaignFieldResult{WinnerId=winner,Attacker=attacking?friendly:hostile,Defender=attacking?hostile:friendly,
                    AttackerDeeds=Deeds(scratch,contact.Attacker,report,attacking?BattleSide.Player:BattleSide.Enemy),
                    DefenderDeeds=Deeds(scratch,contact.Defender,report,attacking?BattleSide.Enemy:BattleSide.Player)});
                lastResult=$"{contact.Site}之战 · "+(winner==""?"战平":winner==ours.Id?"我军得胜":"我军失利")+
                    $"　阵亡 {friendly.Dead}，负伤 {friendly.Light+friendly.Heavy}";
                lastFieldWinner=winner;completedFields++;
                tab=0;selected=contact.Site;panelOpen=true;insideCapital=false;
            }
            captiveCard=reviewKey==null?captives.FirstOrDefault():null;
            deferConquest=captiveCard!=null || reviewKey!=null;
            CommitTurns(RunTurns,lastResult);
            deferConquest=false;
            if(reviewKey!=null)OpenGeneral(reviewKey);
            else if(captives.Count>0){
                foreach(string key in captives){
                    var captive=world.FindGeneral(key);if(captive==null || captive.HeldBy=="")continue;
                    captiveCard=key;promiseCommand=false;Draw();
                    while(captiveCard!=null && captive.HeldBy!="")yield return null;
                    captiveCard=null;
                }
                captiveCard=null;tab=5;panelOpen=false;insideCapital=false;Draw();
            }
            else if(reports.Count>0 && tab!=5){tab=5;panelOpen=false;insideCapital=false;Draw();}
            if(reports.Count > 0 && Environment.GetCommandLineArgs().Contains("--gate1-smoke")){
                world.Audit();
                Debug.Log("GATE1_RETURN "+lastResult);
                if(!Environment.GetCommandLineArgs().Contains("--capture-campaign"))Application.Quit();
            }
        }finally{resolvingField=false;}
    }
    bool deferConquest;
    string captiveCard;
    void CaptiveDisposition(General g){
        Paint("scroll",270,66,900,670);
        Label(g.Nation==player?"我将陷阵 · 赎回":"擒获敌将 · 军前听令",300,90,840,60,32,Red,true,TextAnchor.MiddleCenter);
        CourtPortrait(g.Role,590,168,260,g.Origin);
        Label(g.Name,360,445,720,66,46,Ink,true,TextAnchor.MiddleCenter);
        Label($"统军 {General.Stars(g.Skill)}★　潜力 {General.Stars(g.Potential)}★",320,510,800,48,24,Ochre,true,TextAnchor.MiddleCenter);
        string key=g.Key;
        void Offer(bool high,int x){
            bool promise=g.Nation!=player && promiseCommand;
            decimal price=world.OfferPrice(g,high);
            Btn(high?"rich":"offer",(g.Nation==player?"赎回":high?"厚礼招降":"招降")+$" · {price:0}银",x,578,186,48,
                ()=>Act(w=>w.NegotiateGeneral(key,high,promise),"已归队","未能归队"),true,
                world.Nations[player].Silver>=price && (g.Nation==player || world.Willingness(g,high,promise)>=world.RequiredWillingness));
        }
        Offer(false,315);
        if(g.Nation!=player){
            Offer(true,516);
            Btn("promise","授一军 "+(promiseCommand?"✓":""),714,578,144,48,()=>{promiseCommand=!promiseCommand;Draw();},promiseCommand,world.Armies[player+"1"].To=="");
            Btn("release","礼遇放归",876,578,178,48,()=>Act(w=>w.ReleaseGeneral(key),"已放归","未能放归"));
        }
        Btn("later","稍后处置 · 返回疆域",551,650,338,52,()=>captiveCard=null);
    }
    static CommanderDeeds Deeds(Campaign state,Army a,BattleResultReport report,BattleSide side){
        var row=report.Armies.Single(r=>r.Side==side);
        var general=state.GeneralFor(a);
        return new CommanderDeeds{Rating=row.CommanderRating,Impact=row.HighlightImpact,
            Captured=row.CommanderFlight==FlightFate.Captured,
            SpecialtyHighlights=general==null?0:row.HighlightCounts[general.Specialty]};
    }
    static string RewardPreview(Campaign state,Army ours,Army enemy,CampaignForce force,BattleResultReport report){
        var g=state.GeneralFor(ours);
        var theirs=state.GeneralFor(enemy);
        var deeds=Deeds(state,ours,report,BattleSide.Player);
        var row=report.Armies.Single(r=>r.Side==BattleSide.Player);
        var flight=report.Armies.Single(r=>r.Side==BattleSide.Enemy).CommanderFlight;
        string fate=theirs==null?"敌方代理主将":flight==FlightFate.Captured?"新俘敌将 · "+theirs.Name:
            flight==FlightFate.Escaped?theirs.Name+"已脱身":theirs.Name+"未被俘获";
        if(g==null)return fate+"\n本军由代理主将领兵";
        var parts=state.GrowthParts(g,deeds);
        string growth=$"{g.Name}{(deeds.Captured?"（被俘）":"")}　统军 {g.Skill:0.##} → {g.Skill+parts.rating+parts.specialty:0.##} / {g.Potential:0}";
        string basis=$"成长　战评 {deeds.Rating:0.##} 分 +{parts.rating:0.##}　兵种高光奖励 +{parts.specialty:0.##}";
        if(deeds.Impact<=0)basis+="　全军无高光冲击";
        else if(g.Skill+parts.rating+parts.specialty==g.Potential)basis+="　已达潜力上限";
        string events=$"本军兵种事件　{Campaign.Doctrine(g.Specialty)} {deeds.SpecialtyHighlights} 次";
        string hint=new[]{"让枪队停步坚守，正面迎击以它为目标的冲锋骑队。","令盾兵强攻疲弱正面，护住两翼。","让弓手静止锁定射程内、无盾掩护的目标。","让骑队助跑，从侧后冲击受牵制或阵型破损的敌队。"}[g.Specialty];
        return growth+"　｜　"+fate+"\n"+basis+"\n主将施训　"+force.FormationEffect(row)+"\n"+events+
            (deeds.SpecialtyHighlights==0?"\n下战可试　"+hint:"");
    }
    CampaignForce ToField(Campaign state,Army a){
        var g=state.GeneralFor(a);
        return new CampaignForce{Nation=names[a.Nation],Commander=a.Commander==""?names[a.Nation]+"军主将":a.Commander,
        Soldiers=a.Soldiers,Training=a.Training,Energy=a.Energy,Specialty=g?.Specialty??-1,
        Rank=g==null?"代理":$"{General.Stars(g.Skill)}★ 潜{General.Stars(g.Potential)}",
        Bounty=g==null?"代理主将领军":a.Nation==player?state.BreakthroughPreview(g):$"悬赏 · 生擒{g.Name}　{General.Stars(g.Skill)}★ 潜{General.Stars(g.Potential)}★",
        GeneralKey=g?.Key??"",Doctrine=g==null?"":Campaign.Doctrine(g.Specialty),FormationBonus=g==null?0:state.FormationBonus(g)};
    }

    IEnumerator EnterField(CampaignMatch match){
        var home=gameObject.scene;
        var roots=home.GetRootGameObjects().Where(r=>r!=gameObject && r.activeSelf).ToArray();
        foreach(var root in roots)root.SetActive(false);
        CampaignMatch.Current=match;
        yield return SceneManager.LoadSceneAsync("Field",LoadSceneMode.Additive);
        while(match.Result==null)yield return null;
        SceneManager.SetActiveScene(home);
        yield return SceneManager.UnloadSceneAsync("Field");
        CampaignMatch.Current=null;
        foreach(var root in roots)root.SetActive(true);
    }
}
