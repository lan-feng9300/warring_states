#nullable disable
using Newtonsoft.Json.Linq;
using WarringStates.BattleCore;
using System;
using System.Linq;
using System.Collections.Generic;
using WarringStates.BattleCore.FieldBattle;

namespace Hexi
{
    // Passed in memory by the campaign; the standalone theatre uses its demonstration fixture.
    public sealed class CampaignForce
    {
        public string Nation, Commander, Rank="", Bounty="";
        public int Soldiers, Energy;
        public decimal Training, FormationBonus;
        public int Specialty=-1;
        public string Doctrine="", GeneralKey="";
        readonly Dictionary<string,decimal> formationChanges=new Dictionary<string,decimal>();
        public string FormationEffect(ArmyReport row){
            var gains=row.Squads.Where(s=>s.Initial>0 && formationChanges.ContainsKey(s.Id)).Select(s=>formationChanges[s.Id]).ToArray();
            if(gains.Length==0)return "本场无受训编队";
            string amount=gains.Min()==gains.Max()?$"+{gains[0]:0.##}":$"+{gains.Min():0.##}～+{gains.Max():0.##}";
            return $"{gains.Length} 支{new[]{"枪","盾","弓","骑"}[Specialty]}队开战阵型 {amount}";
        }

        public void Muster(ArmyInput army){
            formationChanges.Clear();army.CommanderId=Commander;
            var squads=army.Squads;
            long weights=squads.Sum(s=>(long)s.Soldiers);
            var products=squads.Select(s=>(long)s.Soldiers*Soldiers).ToArray();
            for(int i=0;i<squads.Length;i++){
                squads[i].Soldiers=(int)(products[i]/weights);
                squads[i].Energy=Energy;squads[i].Training=Training;
                if((int)squads[i].Unit==Specialty && squads[i].Id!=army.BatteryCrewId){
                    decimal before=squads[i].Formation;
                    squads[i].Formation=Math.Min(100,before+FormationBonus);
                    formationChanges[squads[i].Id]=squads[i].Formation-before;
                }
            }
            int left=Soldiers-squads.Sum(s=>s.Soldiers);
            foreach(int i in Enumerable.Range(0,squads.Length).OrderByDescending(i=>products[i]%weights).Take(left))squads[i].Soldiers++;
            army.Squads=squads.Where(s=>s.Soldiers>0).ToArray();
            if(!army.Squads.Any(s=>s.Id==army.CommanderGuardId))army.CommanderGuardId=null;
            if(!army.Squads.Any(s=>s.Id==army.BatteryCrewId))army.BatteryCrewId=null;
            army.Stock=new MusterStock{Limit=Soldiers,Available=Enumerable.Range(0,4)
                .Select(i=>army.Squads.Where(s=>(int)s.Unit==i).Sum(s=>s.Soldiers)).ToArray()};
        }
    }

    public sealed class CampaignMatch
    {
        public static ArmyInput Army(JObject data, bool han){
            var rows=(JArray)data[han?"Han":"Wei"];var prefix=han?"H":"W";
            return new ArmyInput{
                Stock=data[han?"HanStock":"WeiStock"].ToObject<MusterStock>(),
                CommanderGuardId=(string)data[han?"HanGuard":"WeiGuard"],
                BatteryCrewId=(string)data[han?"HanBattery":"WeiBattery"],Shape=han?ArmyFormation.None:ArmyFormation.Arrowhead,
                CommanderId=han?"韩昭":"魏将",Stance=han?Stance.Steady:Stance.Assault,
                Controller=han?(AiTemplate?)null:AiTemplate.CentralBreakthrough,
                Squads=rows.Select((r,i)=>new SquadFixture{Id=prefix+i,Unit=(UnitType)Enum.Parse(typeof(UnitType),(string)r[0]),
                    Column=(int)r[1],Row=(int)r[2],Soldiers=(int)r[3],Morale=78,Energy=90,Training=75,Formation=85,
                    Role=prefix+i==(string)data["HiddenId"]?SquadRole.Reserve:SquadRole.Frontline}).ToArray()};
        }
        public static CampaignMatch Current;
        public string Id, Site;
        public uint Seed;
        public CampaignForce Player, Enemy;
        public Func<BattleResultReport,string> Rewards;
        public Func<BattleResultReport,BattleSide,bool> Promoted;
        public bool SkipCeremony;
        public BattleResultReport Result {get;private set;}
        public string ReviewKey {get;private set;}
        public bool Settle(BattleResultReport report,string reviewKey=null){
            if(Result!=null || report.BattleId!=Id)return false;
            ReviewKey=reviewKey;Result=report;return true;
        }
    }
}
