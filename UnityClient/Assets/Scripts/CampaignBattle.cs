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
                yield return EnterField(match);
                var report=match.Result;
                reviewKey=match.ReviewKey;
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
            CommitTurns(RunTurns,lastResult);
            if(reviewKey!=null)OpenGeneral(reviewKey);
            if(reports.Count > 0 && Environment.GetCommandLineArgs().Contains("--gate1-smoke")){
                world.Audit();
                Debug.Log("GATE1_RETURN "+lastResult);
                if(!Environment.GetCommandLineArgs().Contains("--capture-campaign"))Application.Quit();
            }
        }finally{resolvingField=false;}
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
