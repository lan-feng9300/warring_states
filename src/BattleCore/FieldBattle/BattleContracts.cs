using System;
using System.Collections.Generic;
using System.Linq;

namespace WarringStates.BattleCore.FieldBattle
{
    public sealed class BattleInputSnapshot
    {
        public string BattleId = "";
        public string RulesVersion = "";
        public bool CommandBattle;
        // Only used by a designated defensive objective. Null retains the field rules.
        public BattleSide? Defender;
        public int DefenseTargetTicks;
        public uint Seed;
        public CoverPatch[] Woodland = Array.Empty<CoverPatch>();
        public ArmyInput Player = new ArmyInput(), Enemy = new ArmyInput();
        // Tick numbers start at 1. Same-tick commands execute in supplied order.
        public BattleCommand[] Commands = Array.Empty<BattleCommand>();
    }

    // Save alongside the frozen BattleInputSnapshot. Restore replays at most 190 integer ticks.
    public sealed class BattleCheckpoint
    {
        public string BattleId = "", RulesVersion = "";
        public uint Seed, RandomState;
        public int Tick;
        public BattleCommand[] LiveCommands = Array.Empty<BattleCommand>();
    }

    public sealed class ArmyInput
    {
        public ArmyFormation Shape;
        public MusterStock? Stock;
        public string? BatteryCrewId;
        public string? CommanderGuardId;
        public string CommanderId = "";
        public Stance Stance;
        public AiTemplate? Controller;
        public SquadFixture[] Squads = Array.Empty<SquadFixture>();
    }

    public sealed class BattleResultReport
    {
        public string BattleId = "", RulesVersion = "", Reason = "";
        public uint Seed, FinalRandomState;
        public int DecisionTick, ElapsedTicks;
        public BattleOutcome Outcome;
        public ArmyReport[] Armies = Array.Empty<ArmyReport>();
        public HighlightClip[] Clips = Array.Empty<HighlightClip>();
        public BattleEvent[] Timeline = Array.Empty<BattleEvent>();
    }

    public enum DirectorKind { CavalryBreach, SpearCounter, HeavyAdvance, ArrowStorm, DominoRout, Encirclement, CommanderCapture, StoneStrike, CavalryContact, ChargeBlocked, GuardRout }
    public enum OpeningKind { OpenFlank, ExposedArchers, IsolatedCommander, IncomingCharge, WeakFront, ClearShot }

    public sealed class ContactFrame
    {
        public int Tick { get; }
        public decimal SourceX { get; }
        public decimal SourceY { get; }
        public decimal TargetX { get; }
        public decimal TargetY { get; }
        public ContactFrame(int tick,decimal sourceX,decimal sourceY,decimal targetX,decimal targetY)
        {
            Tick=tick; SourceX=sourceX; SourceY=sourceY; TargetX=targetX; TargetY=targetY;
        }
    }

    public sealed class DirectorEvent
    {
        public DirectorKind Kind { get; }
        public string CommentaryKey => Kind.ToString();
        public string CommanderId { get; }
        public string SourceId { get; }
        public string TargetId { get; }
        public bool CutIn { get; }
        public ContactFrame Anchor { get; }
        public string Caption { get; }
        public string CommandId { get; }
        public decimal Impact { get; }
        public DirectorEvent(DirectorKind kind,string commanderId,string sourceId,string targetId,
            ContactFrame anchor,string caption,bool cutIn,string commandId,decimal impact)
        {
            Kind=kind; CommanderId=commanderId; SourceId=sourceId; TargetId=targetId;
            Anchor=anchor; Caption=caption; CutIn=cutIn; CommandId=commandId; Impact=impact;
        }
    }

    public sealed class HighlightClip
    {
        public DirectorEvent Event { get; }
        public ContactFrame[] Frames { get; }
        public HighlightClip(DirectorEvent @event,ContactFrame[] frames){Event=@event;Frames=frames;}
    }

    public sealed class ArmyReport
    {
        public BattleSide Side;
        public string CommanderId = "";
        public decimal CommanderRating;
        public string? CommanderGuardId;
        public FlightFate? CommanderFlight;
        public decimal OrganizedFraction, HighlightImpact;
        public int[] HighlightCounts = new int[4];
        public SquadLedger[] Squads = Array.Empty<SquadLedger>();
    }

    public sealed class SquadLedger
    {
        public string Id = "";
        public int Initial, Returned, LightWounded, HeavyWounded, Dead, Captured, Escaped;
        public FlightFate Flight;
    }

    public enum FlightFate { None, Escaped, Captured }

    // Unsigned 32-bit LCG, including seed zero. The complete state is one serializable uint.
    public sealed class BattleRandom
    {
        public uint State { get; private set; }
        public BattleRandom(uint savedState) { State = savedState; }
        public decimal NextFraction()
        {
            State = unchecked(1664525u * State + 1013904223u);
            return State / 4294967296m;
        }
    }

    public sealed class FieldSquad
    {
        public string Id { get; }
        public BattleSide Side { get; }
        public UnitType Unit { get; }
        public int Initial { get; }
        public int FacingOctant { get; }
        public decimal Training { get; }
        public int Soldiers { get; internal set; }
        public decimal X { get; internal set; }
        public decimal Y { get; internal set; }
        public decimal Morale { get; internal set; }
        public decimal Formation { get; internal set; }
        public decimal Energy { get; internal set; }
        public bool Reserve { get; internal set; }
        public bool Routed { get; internal set; }
        public FlightFate Flight { get; internal set; }
        public bool Active => Soldiers > 0 && !Reserve && !Routed && Flight == FlightFate.None;
        public bool Concealed { get; internal set; }
        public bool Bracing => Active && Holding && !IntendedMove && Unit == UnitType.Spear;
        public bool DirectedCharge { get; internal set; }
        public bool Moving => Active && Moved;
        public string? TargetId => Target?.Id;
        internal CoverPatch? CoverObjective;
        internal int AmbushUntil = -1, CoverWindow, SortieUntil = -1;
        public bool ForestSortie { get; internal set; }
        internal int Direction => Side == BattleSide.Player ? 1 : -1;
        internal bool IntendedMove, AwaitingArrival, Holding, FallingBack, Moved, Flanking;
        internal int LocalFrom, LocalUntil, Prepared, RunUp, NextHighlight, Controlled, TrappedDead;
        internal string LocalCommandId = "", BuffCommandId = "";
        internal int BuffUntil, NextPanic;
        internal FieldSquad? PanicSource, PursuitTarget, SupportTarget;
        internal int PursuitFrom;
        internal CommandType? Local;
        internal string? OrderedTarget;
        internal BattleZone? OrderedZone;
        internal FieldSquad? Bypass;
        internal decimal BypassX;
        internal FieldSquad? Target, PreparedTarget, FlankTarget;
        internal decimal FlankX;
        internal bool OnFlankLane, PastFlank;
        internal decimal DamageRemainder;
        public int LastEffectiveAttack { get; internal set; }
        internal string? BlockedBy;
        internal FieldSquad(SquadFixture input, BattleSide side, DeploymentRules grid)
        {
            Id = input.Id;
            Unit = input.Unit;
            Side = side;
            Initial = Soldiers = input.Soldiers;
            FacingOctant = input.FacingOctant;
            Training = input.Training;
            Morale = input.Morale ?? throw new ArgumentException("Missing initial morale.");
            Formation = input.Formation;
            Energy = input.Energy;
            Reserve = input.Role == SquadRole.Reserve;
            X = (input.Column + 0.5m) * grid.Cell;
            var home = grid.RearInset + input.Row * grid.Cell;
            Y = side == BattleSide.Player ? home : grid.Depth - home;
        }
    }

    internal sealed class FieldArmy
    {
        internal readonly ArmyFormation Shape;
        internal readonly FieldSquad? Battery, CommanderGuard;
        internal int NextStone;
        internal readonly string Commander;
        internal readonly AiTemplate? Controller;
        internal readonly BattleSide Side;
        internal readonly FieldSquad[] Squads;
        internal readonly long Initial;
        internal long Organized => Squads.Where(s => !s.Routed && s.Flight == FlightFate.None).Sum(s => (long)s.Soldiers);
        internal Stance Stance;
        internal int NextStance, NextLocal, NextOrder, CollapseTicks;
        internal readonly int[] OrderReady = new int[3], Counts = new int[4];
        internal decimal Authority, Impact;
        internal FieldArmy(ArmyInput army, BattleSide side, FieldRules rules)
        {
            if (!Enum.IsDefined(typeof(ArmyFormation),army.Shape) || (army.Stock!=null && !army.Stock.Allows(army.Squads)) ||
                army.Squads.Any(s=>s.FacingOctant<0 || s.FacingOctant>7)) throw new ArgumentException("Invalid formation, stock or facing.");
            Shape=army.Shape;
            Commander = army.CommanderId;
            Controller = army.Controller;
            Stance = army.Stance;
            Side = side;
            Authority = rules.Command.AuthorityInitial;
            var grid = rules.Deployment;
            if (string.IsNullOrWhiteSpace(Commander) || !Enum.IsDefined(typeof(Stance), Stance) ||
                (Controller.HasValue && !Enum.IsDefined(typeof(AiTemplate), Controller.Value)) ||
                army.Squads.Length == 0 || army.Squads.Length > grid.MaxSquads ||
                army.Squads.Count(s => s.Role == SquadRole.Reserve) > grid.MaxReserves ||
                army.Squads.Select(s => (s.Column, s.Row)).Distinct().Count() != army.Squads.Length)
                throw new ArgumentException("Invalid army or overlapping deployment.");
            foreach (var s in army.Squads)
                if (string.IsNullOrWhiteSpace(s.Id) || s.Soldiers <= 0 || s.Column < 0 || s.Column >= grid.Columns ||
                    s.Row < 0 || s.Row >= grid.Rows || !Enum.IsDefined(typeof(UnitType), s.Unit) ||
                    !Enum.IsDefined(typeof(SquadRole), s.Role) || s.Morale == null ||
                    new[] { s.Energy, s.Formation, s.Training, s.Morale.Value }.Any(v => v < 0 || v > 100))
                    throw new ArgumentException("Invalid squad: " + s.Id);
            Squads = army.Squads.OrderBy(s => s.Id, StringComparer.Ordinal).Select(s => new FieldSquad(s, side, grid)).ToArray();
            if(army.BatteryCrewId!=null) Battery=Squads.SingleOrDefault(s=>s.Id==army.BatteryCrewId) ?? throw new ArgumentException("Unknown siege crew.");
            if(army.CommanderGuardId!=null) CommanderGuard=Squads.SingleOrDefault(s=>s.Id==army.CommanderGuardId)
                ?? throw new ArgumentException("Unknown commander guard.");
            Initial = Squads.Sum(s => (long)s.Initial);
        }
    }
}
