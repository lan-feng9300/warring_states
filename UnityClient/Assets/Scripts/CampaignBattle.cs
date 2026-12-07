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
        string lastResult="";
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
                    Player=ToField(ours),Enemy=ToField(theirs)};
                yield return EnterField(match);
                var report=match.Result;
                FieldLosses Losses(BattleSide side){
                    var rows=report.Armies.Single(a=>a.Side==side).Squads;
                    return new FieldLosses{Initial=rows.Sum(s=>s.Initial),Returned=rows.Sum(s=>s.Returned),
                        Dead=rows.Sum(s=>s.Dead),Light=rows.Sum(s=>s.LightWounded),Heavy=rows.Sum(s=>s.HeavyWounded),
                        Captured=rows.Sum(s=>s.Captured),Escaped=rows.Sum(s=>s.Escaped)};
                }
                var friendly=Losses(BattleSide.Player);var hostile=Losses(BattleSide.Enemy);
                string winner=report.Outcome==BattleOutcome.Draw?"":report.Outcome==BattleOutcome.PlayerVictory?ours.Id:theirs.Id;
                reports.Add(contact.Key,new CampaignFieldResult{WinnerId=winner,Attacker=attacking?friendly:hostile,Defender=attacking?hostile:friendly});
                lastResult=$"{contact.Site}之战 · "+(winner==""?"战平":winner==ours.Id?"我军得胜":"我军失利")+
                    $"　阵亡 {friendly.Dead}，负伤 {friendly.Light+friendly.Heavy}";
                lastFieldWinner=winner;completedFields++;
                tab=0;selected=contact.Site;panelOpen=true;insideCapital=false;
            }
            CommitTurns(RunTurns,lastResult);
            if(reports.Count > 0 && Environment.GetCommandLineArgs().Contains("--gate1-smoke")){
                world.Audit();
                Debug.Log("GATE1_RETURN "+lastResult);
                if(!Environment.GetCommandLineArgs().Contains("--capture-campaign"))Application.Quit();
            }
        }finally{resolvingField=false;}
    }
    CampaignForce ToField(Army a)=>new CampaignForce{Nation=names[a.Nation],Commander=a.Commander==""?names[a.Nation]+"军主将":a.Commander,
        Soldiers=a.Soldiers,Training=a.Training,Energy=a.Energy};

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
