#nullable enable
using System;

namespace WarringStates.BattleCore
{
    public enum UnitType { Spear, Shield, Archer, Cavalry }
    public enum TerrainType { Plains, Pass }
    public enum BattleObjective { Field, Defense }
    public enum Stance { Steady, Assault, Flank, Withdraw }
    public enum SquadRole { Frontline, Ranged, Flank, Reserve }
    public enum Specialization { None, Cavalry, IronWall }

    public enum AiTemplate
    {
        CentralBreakthrough,
        FlankEnvelopment,
        SteadyAttrition,
        BaitAndCounter,
        ReserveCounter
    }

    public sealed class FixtureConfig
    {
        public string Version { get; set; } = string.Empty;
        public BattleFixture[] Battles { get; set; } = Array.Empty<BattleFixture>();
    }

    public sealed class BattleFixture
    {
        public string Id { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public TerrainType Terrain { get; set; }
        public BattleObjective Objective { get; set; }
        public int? DefenseTargetTicks { get; set; }
        public int[] Seeds { get; set; } = Array.Empty<int>();
        public SideFixture Player { get; set; } = new SideFixture();
        public SideFixture Enemy { get; set; } = new SideFixture();
    }

    public sealed class SideFixture
    {
        public string Name { get; set; } = string.Empty;
        public AiTemplate AiTemplate { get; set; }
        public Stance InitialStance { get; set; }
        public SquadFixture[] Squads { get; set; } = Array.Empty<SquadFixture>();
        public OfficerFixture Commander { get; set; } = new OfficerFixture();
        public OfficerFixture? Vanguard { get; set; }
        public OfficerFixture? Strategist { get; set; }
    }

    public sealed class SquadFixture
    {
        public string Id { get; set; } = string.Empty;
        public UnitType Unit { get; set; }
        public int Soldiers { get; set; }
        public decimal Training { get; set; }
        public decimal? Morale { get; set; }
        public decimal Energy { get; set; }
        public decimal Formation { get; set; }
        public int FacingOctant { get; set; }
        public int Column { get; set; }
        public int Row { get; set; }
        public SquadRole Role { get; set; }
    }

    public sealed class OfficerFixture
    {
        public string Id { get; set; } = string.Empty;
        public string SquadId { get; set; } = string.Empty;
        public decimal Command { get; set; }
        public decimal Valor { get; set; }
        public decimal Strategy { get; set; }
        public decimal Rating { get; set; }
        public Specialization Specialization { get; set; }
    }
}
