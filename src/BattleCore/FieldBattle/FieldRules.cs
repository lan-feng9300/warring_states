using System;
using System.Linq;

namespace WarringStates.BattleCore.FieldBattle
{
    // Array order is UnitType for units, highlights and each versus row.
    // Order prices and cooldowns use Rally, Breakthrough, Feint.
    public sealed class FieldRules
    {
        public string Version = "";
        public int TickSeconds;
        public OpportunityRules? Opportunities;
        public TacticalRules Tactics = new TacticalRules();
        public DeploymentRules Deployment = new DeploymentRules();
        public TroopRules[] Units = Array.Empty<TroopRules>();
        public HighlightRules[] Highlights = Array.Empty<HighlightRules>();
        public CombatRules Combat = new CombatRules();
        public CommandRules Command = new CommandRules();
        public NpcRules Ai = new NpcRules();
        public EndRules End = new EndRules();
        public LossRules Losses = new LossRules();
        public RatingRules Rating = new RatingRules();

        public void Validate()
        {
            bool Fraction(decimal value) => value >= 0 && value <= 1;
            bool Stat(decimal value) => value >= 0 && value <= 100;
            bool Nonnegative(params decimal[] values) => values.All(v => v >= 0);
            if (Opportunities != null && (Opportunities.PursuitSpeed<1 || Opportunities.OverrunRatio<=1 || Opportunities.WindowTicks<1 || Opportunities.ChaseTicks<1 || Opportunities.ChaseTicks>8 || !Stat(Opportunities.PanicMorale) || Opportunities.PanicCooldown < 1 || Opportunities.ApproachTicks < 1))
                throw new ArgumentException("Invalid tactical opportunity rules.");
            var d = Deployment;
            if (string.IsNullOrWhiteSpace(Version) || TickSeconds != 1 || d.Columns != 6 || d.Rows != 4 ||
                d.MaxSquads != 8 || d.MaxReserves < 0 || d.MaxReserves > 2 || d.Cell <= 0 || d.RearInset < 0 ||
                d.Depth <= 2 * (d.RearInset + (d.Rows - 1) * d.Cell) ||
                d.MeleeRange <= 0 || d.SupportRadius <= 0 || d.FlankOffset <= 0)
                throw new ArgumentException("Invalid clock or deployment grid.");

            if (Units.Length != 4 || Highlights.Length != 4) throw new ArgumentException("Expected four unit rules.");
            for (int i = 0; i < Units.Length; i++)
            {
                var u = Units[i];
                var h = Highlights[i];
                if ((int)u.Unit != i || (int)h.Unit != i || u.Defense <= 0 || u.Attack <= 0 || u.Speed <= 0 ||
                    u.Range <= 0 || u.Versus.Length != 4 || u.Versus.Any(v => v <= 0) || h.Prepare < 1 ||
                    h.Cooldown < 1 || !Stat(h.MinFormation) || !Stat(h.MinEnergy) || !Stat(h.Cost) ||
                    !Nonnegative(h.Morale, h.Formation))
                    throw new ArgumentException("Invalid troop or highlight: " + (UnitType)i);
            }

            var c = Combat;
            if (new[]{c.FrontShare,c.ChargeShare,c.RangedShare}.Any(v=>v<=0 || v>1) || !Fraction(c.Variation) || !Fraction(c.BaseEffect) || !Stat(c.RoutBelow) ||
                !Stat(c.WeakFormation) || !Stat(c.CoverFormation) || !Stat(c.TiredEnergy) ||
                !Nonnegative(c.DamageRate, c.ArcherMelee, c.ChargeMultiplier, c.BracedMultiplier, c.ShieldBlock,
                    c.RunSpeed, c.CoverHalfWidth, c.MoraleLossPerPercent, c.FormationLossPerPercent,
                    c.EnergyCost, c.IdleEnergy, c.IdleFormation, c.SteadyDamage, c.SteadyFormationLoss, c.AssaultDamage))
                throw new ArgumentException("Invalid combat formula.");

            var p = Command;
            if (p.LocalCooldown != 12 || p.LocalDuration < 1 || p.StanceCooldown < 1 || p.OrderSharedCooldown < 1 ||
                p.BreakthroughDuration < 1 || p.OrderCosts.Length != 3 || p.OrderCooldowns.Length != 3 ||
                p.OrderCosts.Any(v => v < 0 || v > p.AuthorityMax) || p.OrderCooldowns.Any(v => v <= 0) ||
                p.AuthorityInitial < 0 || p.AuthorityInitial > p.AuthorityMax ||
                !Nonnegative(p.ReserveMorale, p.EngagedGain, p.RoutGain, p.RallyMorale, p.BreakthroughBonus,
                    p.FeintMorale, p.FeintFormation) || Ai.Interval != 3 || Ai.PressureRatio <= 0 ||
                !Fraction(Ai.ReserveRatio) || !Stat(Ai.RallyBelow) || !Fraction(Ai.OverextendedFraction))
                throw new ArgumentException("Invalid command or NPC rules.");

            var e = End;
            if (e.Timeout != 180 || e.CollapseHold < 1 || !Fraction(e.CollapseFraction) ||
                e.PursuitLimit < 0 || e.PursuitLimit > 10 || e.ControlHold != 3 || e.EscapedCapture != 0 ||
                e.EnclosedCapture != 1 || !Fraction(e.ContactCapture) || e.TrappedDeath < 0 || e.TrappedDeath > 0.1m ||
                e.ExitRadius <= 0 || e.ContactRadius <= 0 || e.EscapeSpeed <= 0)
                throw new ArgumentException("Invalid outcome or pursuit rules.");

            if (Rating.ImpactScale <= 0 || !Fraction(Losses.LightWoundFraction) ||
                new[] { Losses.Victory, Losses.EnclosedDefeat, Losses.Other }
                    .Any(row => row.Length != 4 || row.Any(v => v < 0) || row.Sum() != 1))
                throw new ArgumentException("Invalid rating or casualty distribution.");
        }
    }

    public sealed class OpportunityRules
    {
        public decimal OverrunRatio=2.5m, PursuitSpeed=2m;
        public int WindowTicks=3, ChaseTicks=8;
        public decimal PanicMorale;
        public int PanicCooldown, ApproachTicks;
    }
    public sealed class DeploymentRules
    {
        public int Columns, Rows, MaxSquads, MaxReserves;
        public decimal Cell, RearInset, Depth, SupportRadius, MeleeRange, FlankOffset;
    }
    public sealed class TroopRules
    {
        public UnitType Unit;
        public decimal Attack, Defense, Speed, Range;
        public decimal[] Versus = Array.Empty<decimal>();
    }
    public sealed class HighlightRules
    {
        public UnitType Unit;
        public int Prepare, Cooldown;
        public decimal MinFormation, MinEnergy, Cost, Morale, Formation;
    }
    public sealed class CombatRules
    {
        public decimal FrontShare=1, ChargeShare=1, RangedShare=1;
        public decimal DamageRate, BaseEffect, Variation, ArcherMelee, ChargeMultiplier, BracedMultiplier,
            ShieldBlock, CoverFormation, WeakFormation, TiredEnergy, RunSpeed, CoverHalfWidth,
            MoraleLossPerPercent, FormationLossPerPercent, EnergyCost, IdleEnergy, IdleFormation,
            RoutBelow, SteadyDamage, SteadyFormationLoss, AssaultDamage;
    }
    public sealed class CommandRules
    {
        public int StanceCooldown, LocalCooldown, LocalDuration, OrderSharedCooldown, BreakthroughDuration;
        public decimal ReserveMorale, AuthorityInitial, AuthorityMax, EngagedGain, RoutGain,
            RallyMorale, BreakthroughBonus, FeintMorale, FeintFormation;
        public decimal[] OrderCosts = Array.Empty<decimal>();
        public int[] OrderCooldowns = Array.Empty<int>();
    }
    public sealed class NpcRules
    {
        public int Interval;
        public decimal PressureRatio, ReserveRatio, RallyBelow, OverextendedFraction;
    }
    public sealed class EndRules
    {
        public int Timeout, CollapseHold, PursuitLimit, ControlHold;
        public decimal CollapseFraction, ExitRadius, ContactRadius, EscapeSpeed, ContactCapture,
            TrappedDeath, EscapedCapture, EnclosedCapture;
    }
    public sealed class LossRules
    {
        // Pools in order: dead, wounded, dispersed, captured.
        public decimal[] Victory = Array.Empty<decimal>(), EnclosedDefeat = Array.Empty<decimal>(), Other = Array.Empty<decimal>();
        public decimal LightWoundFraction;
    }
    public sealed class RatingRules
    {
        public decimal Base, OrganizedWeight, ImpactWeight, OutcomeWeight, ImpactScale;
    }
}
