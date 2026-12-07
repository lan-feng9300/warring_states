using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using WarringStates.BattleCore;
using WarringStates.BattleCore.FieldBattle;

namespace Hexi
{
    public sealed partial class Theatre
    {
        static readonly string[] IntelNames={"枪兵","盾兵","弓兵","骑兵","砲队"};
        RectTransform intelPanel;
        Text intelTitle,intelTotals,intelAdvice,selectedDoctrine;
        readonly Text[] enemyNumbers=new Text[5],enemyShares=new Text[5],ownNumbers=new Text[5];
        readonly RectTransform[] shareBars=new RectTransform[5];
        int intelTick=-1;
        int Wisdom=>scouted?(int)data["Strategy"]:52;
        bool AmbushKnown=>CampaignMatch.Current==null && Wisdom>=(int)data["RevealAt"];
        static int Category(string id,UnitType unit,string crew)=>id==crew?4:(int)unit;
        static int[] MusterCounts(SquadFixture[] squads,string crew,string unknown=null){
            var counts=new int[IntelNames.Length];
            foreach(var s in squads)if(s.Id!=unknown)counts[Category(s.Id,s.Unit,crew)]+=s.Soldiers;
            return counts;
        }
        int[] ScoutedCounts()=>CampaignMatch.Current!=null
            ? MusterCounts(input.Enemy.Squads.Where(s=>s.Role!=SquadRole.Reserve).ToArray(),input.Enemy.BatteryCrewId)
            : MusterCounts(input.Enemy.Squads,input.Enemy.BatteryCrewId,AmbushKnown?null:(string)data["HiddenId"]);
        static string Share(int count,int total)=>total==0?"—":(100m*count/total).ToString("0.#")+"%";

        void BuildIntelPanel(RectTransform parent,bool live){
            var p=intelPanel=Panel("敌军兵势",parent,1004,live?90:394,404,live?375:349,C("28332e"));
            p.GetComponent<Image>().raycastTarget=true;
            var paper=C("f5e4c2");var gold=C("e3bd7d");var muted=C("c7c9b6");
            Panel("卷边",p,0,0,404,3,C("b09060"));
            intelTitle=Label(p,"",16,8,372,40,25,paper,true);
            intelTotals=Label(p,"",16,50,376,33,21,gold);
            Panel("分隔",p,16,89,372,1,C("586052"));
            Label(p,"兵种",16,93,86,29,17,muted);
            int numberX=live?113:155;int shareX=live?200:295;
            Label(p,live?Hostile+"军":"人数",numberX,93,80,29,17,muted,false,TextAnchor.MiddleRight);
            Label(p,"敌占比",shareX,93,82,29,17,muted,false,TextAnchor.MiddleRight);
            if(live)Label(p,Friendly+"军",291,93,92,29,17,muted,false,TextAnchor.MiddleRight);
            for(int i=0;i<IntelNames.Length;i++){
                int y=122+i*29;
                shareBars[i]=Panel("占比",p,16,y+25,0,2,C("b57857"));
                Label(p,IntelNames[i],16,y,90,27,19,paper);
                enemyNumbers[i]=Label(p,"",numberX-3,y,83,27,20,paper,false,TextAnchor.MiddleRight);
                enemyShares[i]=Label(p,"",shareX-1,y,83,27,18,gold,false,TextAnchor.MiddleRight);
                if(live)ownNumbers[i]=Label(p,"",289,y,94,27,20,C("a6d4c7"),false,TextAnchor.MiddleRight);
            }
            Panel("分隔",p,16,273,372,1,C("586052"));
            intelAdvice=Label(p,"",16,280,376,live?87:64,19,paper);
        }

        string Doctrine(int unit){
            decimal matchup(UnitType a,UnitType d)=>rules.Units[(int)a].Versus[(int)d];
            switch(unit){
                case 0:return $"枪对骑 ×{matchup(UnitType.Spear,UnitType.Cavalry):0.##}，停步坚守可正面拒马。";
                case 1:return $"盾阵面敌坚守，可将受掩护者的箭伤降至 {rules.Combat.ShieldBlock:0%}。";
                case 2:return $"弓对枪 ×{matchup(UnitType.Archer,UnitType.Spear):0.##}，被近身时伤害仅余 {rules.Combat.ArcherMelee:0%}。";
                case 3:return $"骑对弓 ×{matchup(UnitType.Cavalry,UnitType.Archer):0.##}，从侧翼切入，避开正面枪阵。";
                default:return "砲石可伤及落点周围多队；部署在后两排。";
            }
        }
        void RefreshIntel(int[] enemy,int[] own,bool live){
            int total=enemy.Sum();
            intelTitle.text=live?"敌军战况 · 在场可见":AmbushKnown?"敌方 · "+Hostile+"军（已核实）":"敌方 · "+Hostile+"军（已探明）";
            intelTotals.text=live?$"{Hostile} {total:N0} 人　／　{Friendly} {own.Sum():N0} 人":$"敌军兵力　{total:N0} 人";
            for(int i=0;i<enemy.Length;i++){
                enemyNumbers[i].text=enemy[i].ToString("N0");ownNumbers[i].text=own[i].ToString("N0");
                enemyShares[i].text=Share(enemy[i],total);
                shareBars[i].sizeDelta=new Vector2(total>0?88f*enemy[i]/total:0,2);
            }
            string[] advice={"枪多：弓阵隔阵射枪，骑兵避其正面。","盾多：引开盾墙，从侧翼绕过掩护。","弓多：前排盾阵挡箭，骑兵绕侧攻弓。","骑多：枪阵守住正面，护住后排弓兵。","砲多：分散编队，移动避开砲石落点。"};
            var leaders=Enumerable.Range(0,enemy.Length).Where(i=>enemy[i]>0).OrderByDescending(i=>enemy[i]).Take(2);
            intelAdvice.text=total>0?string.Join("\n",leaders.Select(i=>advice[i])):"尚未发现敌军编队";
        }
        void RefreshLiveIntel(){
            if(intelTick==sim.Tick)return;
            var own=new int[5];var enemy=new int[5];
            foreach(var s in sim.Squads){
                if(!s.Active)continue;
                bool hostile=s.Side==BattleSide.Enemy;
                if(hostile&&s.Concealed)continue;
                var counts=hostile?enemy:own;
                counts[Category(s.Id,s.Unit,hostile?input.Enemy.BatteryCrewId:input.Player.BatteryCrewId)]+=s.Soldiers;
            }
            weiCount.text=$"可见 {enemy.Sum():N0} 人";
            if(intelPanel.gameObject.activeSelf)RefreshIntel(enemy,own,true);
            intelTick=sim.Tick;
        }
        void ToggleIntel(){
            intelPanel.gameObject.SetActive(!intelPanel.gameObject.activeSelf);
            intelTick=-1;RefreshLiveIntel();
        }
    }
}
