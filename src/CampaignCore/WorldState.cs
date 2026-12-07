using System.Collections.Generic;

namespace WarringStates.CampaignCore
{
    public sealed class FieldLosses
    {
        public int Initial, Returned, Dead, Light, Heavy, Captured, Escaped;
        public void Validate(int available){
            if(Initial<=0 || Initial>available || Returned<0 || Dead<0 || Light<0 || Heavy<0 || Captured<0 || Escaped<0 ||
                (long)Returned+Dead+Light+Heavy+Captured+Escaped!=Initial)
                throw new System.ArgumentException("Invalid field casualty ledger");
        }
    }
    public sealed class CampaignFieldResult
    {
        public CommanderDeeds? AttackerDeeds, DefenderDeeds;
        public string WinnerId="";
        public FieldLosses Attacker=new FieldLosses(), Defender=new FieldLosses();
    }

    public sealed class Nation
    {
        public NationTier Tier {get;internal set;}
        public string CapitalCityId {get;internal set;}="";
        public bool IsEliminated { get; internal set; }
        public string Id { get; internal set; } = "";
        public decimal Silver { get; internal set; }
        public decimal Grain { get; internal set; }
        internal readonly Dictionary<Landmark,int> Landmarks = new Dictionary<Landmark,int>
        { {Landmark.Palace,1},{Landmark.Academy,1},{Landmark.DrillGround,1},{Landmark.ImperialRoad,1} };
        internal readonly List<Project> Projects = new List<Project>();
        public IReadOnlyDictionary<Landmark,int> CapitalLandmarks => Landmarks;
        public IReadOnlyList<Project> ActiveProjects => Projects;
        public int Stability { get; internal set; }
        public string Policy { get; internal set; } = "Balanced";
        public int PolicyYear { get; internal set; } = -1;
        public bool Train { get; internal set; }
        public decimal Learning { get; internal set; }
        public int Prisoners { get; internal set; } // Own soldiers held abroad, released after the encounter month.
        public int Dispersed { get; internal set; }
        internal Dictionary<string, string> Posts = new Dictionary<string, string>();
    }

    public sealed class City
    {
        public CityStart Site { get; internal set; } = new CityStart();
        public string Owner { get; internal set; } = "";
        public int People { get; internal set; }
        public int PacifyLeft { get; internal set; }
        public int CityLevel { get; internal set; } = 1;
        public int UpgradeMonthsLeft { get; internal set; }
        internal int GateDamage;
        internal decimal BirthRemainder;
    }

    public sealed class Army
    {
        public string CommanderKey {get;internal set;}="";
        public string Commander {get;internal set;}="";
        public string Id { get; internal set; } = "";
        public string Nation { get; internal set; } = "";
        public string At { get; internal set; } = "";
        public string To { get; internal set; } = "";
        public int JourneyTurns { get; internal set; }
        public int Remaining { get; internal set; }
        public int Soldiers { get; internal set; }
        public decimal Training { get; internal set; }
        public int Energy { get; internal set; }
    }

    public sealed class Injury
    {
        public string Army { get; internal set; } = "";
        public int Count { get; internal set; }
        internal decimal ExtraRecovery;
        internal int InitialCount;
        public int DueMonth { get; internal set; }
    }

    public sealed class Entry
    {
        public int Turn { get; internal set; }
        public string Nation { get; internal set; } = "";
        public string Reason { get; internal set; } = "";
        public decimal Silver { get; internal set; }
        public decimal Grain { get; internal set; }
        public int Stability { get; internal set; }
    }
}
