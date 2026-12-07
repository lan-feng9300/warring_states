using System.Collections.Generic;

namespace WarringStates.CampaignCore
{
    public enum NationTier { Major, Minor }
    public sealed class MinorDoctrine
    {
        public int RaidIntervalTurns { get; set; }=12;
        public int GuardBudget { get; set; }=700;
        public int RaidGrainReserve { get; set; }=450;
    }
    public sealed class StartingTalent
    {
        public string Id {get;set;}="";
        public string Name {get;set;}="";
        public int Stars {get;set;}
        public int Skill {get;set;}
        public string StartingPost {get;set;}="";
    }
    public sealed class NationStart
    {
        public NationTier Tier { get; set; }
        public string CapitalCityId { get; set; } = "";
        public string Name { get; set; } = "";
        public string Color { get; set; } = "";
        public StartingTalent[] Roster {get;set;}=System.Array.Empty<StartingTalent>();
        public string[] Talents { get; set; } = System.Array.Empty<string>();
        public int? Training { get; set; }
        public string Id { get; set; } = "";
        public int Silver { get; set; }
        public int Grain { get; set; }
        public int Stability { get; set; }
        public string Base { get; set; } = "";
        public string Front { get; set; } = "";
        public int First { get; set; }
        public int Second { get; set; }
    }

    public sealed class CityStart
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int[] Triangles { get; set; } = System.Array.Empty<int>();
        public float[][] Polygon { get; set; } = System.Array.Empty<float[]>();
        public string Id { get; set; } = "";
        public string Owner { get; set; } = "";
        public string Type { get; set; } = "";
        public int People { get; set; }
        public decimal Tax { get; set; }
        public decimal Harvest { get; set; }
    }

    public sealed class Policy
    {
        public decimal Tax { get; set; }
        public decimal Harvest { get; set; }
        public decimal Levy { get; set; }
        public decimal Training { get; set; }
        public decimal Rations { get; set; }
        public decimal TrainingCost { get; set; }
        public decimal EducationCost { get; set; }
        public decimal ExtraBirthAnnual { get; set; }
    }

    public sealed class Rules
    {
        public decimal Tax { get; set; }
        public decimal Harvest { get; set; }
        public decimal Pay { get; set; }
        public decimal Rations { get; set; }
        public decimal BirthAnnual { get; set; }
        public decimal OfficeBonus { get; set; }
        public int TrainingBudget { get; set; }
        public int EducationBudget { get; set; }
        public int TrainingGain { get; set; }
        public int RestGain { get; set; }
        public int LevyLimit { get; set; }
        public decimal LevyCost { get; set; }
        public int LevyTraining { get; set; }
        public int TrainingStart { get; set; }
        public int EnergyStart { get; set; }
        public int PeaceCooldownTurns { get; set; }
        public decimal AdvantageSurcharge { get; set; }
        public decimal LostCitySurcharge { get; set; }
        public decimal CoreReserveFraction { get; set; }
        public decimal CoreAttackMargin { get; set; }
        public int TrucePrice { get; set; }
        public int TruceTurns { get; set; }
        public int RoadTurns { get; set; }
        public decimal MarchGrain { get; set; }
        public int MarchFatigue { get; set; }
        public int PacifyMonths { get; set; }
        public decimal InitialYield { get; set; }
        public int RecoveryMonths { get; set; }
        public int HeavyRecoveryMonths { get; set; }
        public decimal WinnerLoss { get; set; }
        public decimal LoserLoss { get; set; }
        public decimal DeadShare { get; set; }
        public decimal HeavyShare { get; set; }
        public decimal DisperseShare { get; set; }
        public decimal PrisonerShare { get; set; }
        public int MinGarrison { get; set; }
        public decimal AttackRatio { get; set; }
        public int DefenseScore { get; set; }
        public int AttackScore { get; set; }
        public int IdleScore { get; set; }
        public int GrainReserve { get; set; }
        public int SilverReserve { get; set; }
        public int StabilityLoss { get; set; }
        public int StabilityGain { get; set; }
        public int GrowthCap { get; set; }
    }

    public sealed class AcademyConfig
    {
        internal AcademyConfig For(StartingTalent youth){
            var copy=(AcademyConfig)MemberwiseClone();
            copy.Name=youth.Name;copy.Stars=youth.Stars;
            copy.Potential=Potential/Stars*youth.Stars;
            copy.PupilSkill=youth.Skill;
            return copy;
        }
        public string Name { get; set; } = "";
        public bool StartsAtCourt { get; set; }
        public int Stars { get; set; }
        public decimal TaxWeight { get; set; }
        public decimal LevyWeight { get; set; }
        public int HireCost { get; set; }
        public int Stipend { get; set; }
        public int VeteranAge { get; set; }
        public int PupilAge { get; set; }
        public int MentorAge { get; set; }
        public int MonthsToLearn { get; set; }
        public decimal VeteranSkill { get; set; }
        public decimal PupilSkill { get; set; }
        public decimal Potential { get; set; }
        public decimal MonthlySkill { get; set; }
        public decimal AnnualDecline { get; set; }
    }
    public sealed class CampaignConfig
    {
        public FieldCourtRules FieldCourt { get; set; } = new FieldCourtRules();
        public MinorDoctrine MinorDoctrine { get; set; }=new MinorDoctrine();
        public string[][] Alliances {get;set;}=System.Array.Empty<string[]>();
        public string Version { get; set; } = "";
        public NationStart[] Nations { get; set; } = System.Array.Empty<NationStart>();
        public CityStart[] Cities { get; set; } = System.Array.Empty<CityStart>();
        public Dictionary<string, int> RoadDurations { get; set; } = new Dictionary<string, int>();
        public string[][] Roads { get; set; } = System.Array.Empty<string[]>();
        public Dictionary<string, Policy> Policies { get; set; } = new Dictionary<string, Policy>();
        public Dictionary<string, int> Officers { get; set; } = new Dictionary<string, int>();
        public decimal TalentLearningBonus { get; set; }
        public ConstructionRules Construction { get; set; } = new ConstructionRules();
        public AcademyConfig Academy { get; set; } = new AcademyConfig();
        public Rules Rules { get; set; } = new Rules();
    }
}
