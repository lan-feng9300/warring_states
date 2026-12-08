#nullable enable
using System;
using System.Collections.Generic;

namespace WarringStates.BattleCore
{
    public enum BattleSide { Player, Enemy }
    public enum BattleZone { Left, Center, Right }
    public enum CommandType
    {
        SetStance,
        Hold,
        Charge,
        FallBack,
        DeployReserve,
        Rally,
        Breakthrough,
        Feint,
        EndPursuit,
        EnterWoodland,
        ExploitOpening
    }
    public enum BattleOutcome { PlayerVictory, EnemyVictory, Draw }

    public sealed class BattleCommand
    {
        public string Id { get; set; } = string.Empty;
        public int Tick { get; set; }
        public BattleSide Side { get; set; }
        public CommandType Type { get; set; }
        public string? SquadId { get; set; }
        public string? TargetSquadId { get; set; }
        public string? TargetOfficerId { get; set; }
        public BattleZone? TargetZone { get; set; }
        public Stance? Stance { get; set; }
    }

    public sealed class BattleTickResult
    {
        public int Tick { get; set; }
        public BattleOutcome? Outcome { get; set; }
        public IReadOnlyList<FieldBattle.DirectorEvent> DirectorEvents { get; set; } = Array.Empty<FieldBattle.DirectorEvent>();
        public bool IsComplete { get; set; }
        public IReadOnlyList<BattleEvent> Events { get; set; } = Array.Empty<BattleEvent>();
    }

    public sealed class BattleEvent
    {
        public string Id { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public int Tick { get; set; }
        public string? SourceSquadId { get; set; }
        public string? TargetSquadId { get; set; }
        public string? Reason { get; set; }
        public decimal MoraleDelta { get; set; }
        public decimal FormationDelta { get; set; }
        public IReadOnlyList<string> ContributingCommandIds { get; set; } = Array.Empty<string>();
    }

    public interface IBattleSimulation
    {
        // An implementation owns the state of one battle for one fixture, balance version and seed.
        // Advance exactly one tick. Commands are the inputs for that tick.
        BattleTickResult Advance(IReadOnlyList<BattleCommand> commands);
    }
}
