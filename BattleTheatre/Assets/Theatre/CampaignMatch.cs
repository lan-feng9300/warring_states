using System;
using System.Linq;
using WarringStates.BattleCore.FieldBattle;

namespace Hexi
{
    // Passed in memory by the campaign; the standalone theatre uses its demonstration fixture.
    public sealed class CampaignForce
    {
        public string Nation, Commander;
        public int Soldiers, Energy;
        public decimal Training;

        public void Muster(ArmyInput army){
            army.CommanderId=Commander;
            var squads=army.Squads;
            long weights=squads.Sum(s=>(long)s.Soldiers);
            var products=squads.Select(s=>(long)s.Soldiers*Soldiers).ToArray();
            for(int i=0;i<squads.Length;i++){
                squads[i].Soldiers=(int)(products[i]/weights);
                squads[i].Energy=Energy;squads[i].Training=Training;
            }
            int left=Soldiers-squads.Sum(s=>s.Soldiers);
            foreach(int i in Enumerable.Range(0,squads.Length).OrderByDescending(i=>products[i]%weights).Take(left))squads[i].Soldiers++;
            army.Squads=squads.Where(s=>s.Soldiers>0).ToArray();
            if(!army.Squads.Any(s=>s.Id==army.BatteryCrewId))army.BatteryCrewId=null;
            army.Stock=new MusterStock{Limit=Soldiers,Available=Enumerable.Range(0,4)
                .Select(i=>army.Squads.Where(s=>(int)s.Unit==i).Sum(s=>s.Soldiers)).ToArray()};
        }
    }

    public sealed class CampaignMatch
    {
        public static CampaignMatch Current;
        public string Id, Site;
        public uint Seed;
        public CampaignForce Player, Enemy;
        public BattleResultReport Result;
    }
}
