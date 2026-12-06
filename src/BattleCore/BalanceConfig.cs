using System;

namespace WarringStates.BattleCore
{
    public sealed class BalanceConfig
    {
        public string Version { get; set; } = string.Empty;
        public int TickSeconds { get; set; }
        public UnitTable Units { get; set; } = new UnitTable();
        public BattlefieldBalance Battlefield { get; set; } = new BattlefieldBalance();
        public DamageBalance Damage { get; set; } = new DamageBalance();
        public FormationBalance Formation { get; set; } = new FormationBalance();
        public EnergyBalance Energy { get; set; } = new EnergyBalance();
        public MoraleBalance Morale { get; set; } = new MoraleBalance();
        public HighlightBalance Highlights { get; set; } = new HighlightBalance();
        public CommandsBalance Commands { get; set; } = new CommandsBalance();
        public OrdersBalance Orders { get; set; } = new OrdersBalance();
        public OfficersBalance Officers { get; set; } = new OfficersBalance();
        public SpecializationsBalance Specializations { get; set; } = new SpecializationsBalance();
        public AiBalance Ai { get; set; } = new AiBalance();
        public OutcomeBalance Outcome { get; set; } = new OutcomeBalance();
        public PursuitBalance Pursuit { get; set; } = new PursuitBalance();
        public CasualtySplitBalance CasualtySplit { get; set; } = new CasualtySplitBalance();
    }

    public sealed class UnitTable
    {
        public UnitBalance Spear { get; set; } = new UnitBalance();
        public UnitBalance Shield { get; set; } = new UnitBalance();
        public UnitBalance Archer { get; set; } = new UnitBalance();
        public UnitBalance Cavalry { get; set; } = new UnitBalance();
    }

    public sealed class UnitBalance
    {
        public decimal Attack { get; set; }
        public decimal Defense { get; set; }
        public decimal Speed { get; set; }
        public decimal AttackRange { get; set; }
        public decimal FootprintRadius { get; set; }
    }

    public sealed class BattlefieldBalance
    {
        public decimal Width { get; set; }
        public decimal Depth { get; set; }
        public int DeploymentColumns { get; set; }
        public int DeploymentRows { get; set; }
        public decimal DeploymentCellSize { get; set; }
        public decimal DeploymentRearInset { get; set; }
        public int MaxSquadsPerSide { get; set; }
        public int MaxReserveSquadsPerSide { get; set; }
        public decimal PlainsFrontWidthMultiplier { get; set; }
        public decimal PassFrontWidthMultiplier { get; set; }
        public decimal PassChokeDepth { get; set; }
        public decimal VisibilityRange { get; set; }
        public decimal SupportRadius { get; set; }
        public decimal MeleeRange { get; set; }
        public decimal TurnDegreesPerTick { get; set; }
        public decimal FrontDegrees { get; set; }
        public decimal SideDegrees { get; set; }
    }

    public sealed class DamageBalance
    {
        public decimal Rate { get; set; }
        public decimal FrontalContactRatio { get; set; }
        public decimal RangedContactRatio { get; set; }
        public decimal ChargeContactRatio { get; set; }
        public decimal TrainingBase { get; set; }
        public decimal TrainingSlope { get; set; }
        public decimal EnergyBase { get; set; }
        public decimal EnergySlope { get; set; }
        public decimal MoraleBase { get; set; }
        public decimal MoraleSlope { get; set; }
        public decimal FormationBase { get; set; }
        public decimal FormationSlope { get; set; }
        public decimal StatScale { get; set; }
        public decimal CounterMinMultiplier { get; set; }
        public decimal CounterMaxMultiplier { get; set; }
        public decimal DefaultCounterMultiplier { get; set; }
        public decimal ArcherMeleeMultiplier { get; set; }
    }

    public sealed class FormationBalance
    {
        public decimal Min { get; set; }
        public decimal Max { get; set; }
        public decimal LossPerCasualtyPercentagePoint { get; set; }
        public decimal FlankOrRearLossMultiplier { get; set; }
        public decimal IdleRecoveryPerTick { get; set; }
        public decimal HoldingRecoveryPerTick { get; set; }
    }

    public sealed class EnergyBalance
    {
        public decimal Min { get; set; }
        public decimal Max { get; set; }
        public decimal EngagementCostPerTick { get; set; }
        public decimal FastMoveCostPerTick { get; set; }
        public decimal FastMoveMinSpeed { get; set; }
        public decimal IdleRecoveryPerTick { get; set; }
        public decimal SteadyRecoveryMultiplier { get; set; }
    }

    public sealed class MoraleBalance
    {
        public decimal Min { get; set; }
        public decimal Max { get; set; }
        public decimal RoutBelow { get; set; }
        public int CasualtyWindowTicks { get; set; }
        public decimal CasualtyFractionThreshold { get; set; }
        public decimal CasualtyShock { get; set; }
        public int CasualtyCooldownTicks { get; set; }
        public decimal PanicShock { get; set; }
        public int PanicReceiverCooldownTicks { get; set; }
        public decimal IdleRecoveryPerTick { get; set; }
        public decimal RecoveryCapAboveStart { get; set; }
    }

    public sealed class HighlightBalance
    {
        public SpearHighlightBalance Spear { get; set; } = new SpearHighlightBalance();
        public ShieldHighlightBalance Shield { get; set; } = new ShieldHighlightBalance();
        public ArcherHighlightBalance Archer { get; set; } = new ArcherHighlightBalance();
        public CavalryHighlightBalance Cavalry { get; set; } = new CavalryHighlightBalance();
    }

    public sealed class SpearHighlightBalance
    {
        public decimal MinFormation { get; set; }
        public decimal MinEnergy { get; set; }
        public int PrepareTicks { get; set; }
        public int CooldownTicks { get; set; }
        public decimal EnergyCost { get; set; }
        public decimal MoraleShock { get; set; }
        public decimal FormationShock { get; set; }
        public decimal BracedChargeDamageMultiplier { get; set; }
        public decimal BracedSpearDamageMultiplier { get; set; }
        public int BracedSpearBonusTicks { get; set; }
        public decimal BracedMoraleShock { get; set; }
        public decimal BracedFormationShock { get; set; }
    }

    public sealed class ShieldHighlightBalance
    {
        public decimal MinFormation { get; set; }
        public decimal MinEnergy { get; set; }
        public int PrepareTicks { get; set; }
        public int CooldownTicks { get; set; }
        public decimal TargetFormationAtMost { get; set; }
        public decimal TargetEnergyBelow { get; set; }
        public decimal EnergyCost { get; set; }
        public decimal MoraleShock { get; set; }
        public decimal FormationShock { get; set; }
        public decimal CoverMinFormation { get; set; }
        public decimal CoverArrowDamageMultiplier { get; set; }
    }

    public sealed class ArcherHighlightBalance
    {
        public decimal MinFormation { get; set; }
        public decimal MinEnergy { get; set; }
        public int PrepareTicks { get; set; }
        public int CooldownTicks { get; set; }
        public decimal EnergyCost { get; set; }
        public decimal MoraleShock { get; set; }
        public decimal FormationShock { get; set; }
    }

    public sealed class CavalryHighlightBalance
    {
        public decimal MinFormation { get; set; }
        public decimal MinEnergy { get; set; }
        public int PrepareTicks { get; set; }
        public int CooldownTicks { get; set; }
        public decimal MinRunUpSpeed { get; set; }
        public decimal WindowTargetFormationAtMost { get; set; }
        public decimal WindowShockBonus { get; set; }
        public decimal EnergyCost { get; set; }
        public decimal ChargeDamageMultiplier { get; set; }
        public int ChargeDamageTicks { get; set; }
        public decimal FrontMoraleShock { get; set; }
        public decimal FlankMoraleShock { get; set; }
        public decimal RearMoraleShock { get; set; }
        public decimal FormationShock { get; set; }
    }

    public sealed class CommandsBalance
    {
        public int StanceCooldownTicks { get; set; }
        public int LocalCooldownTicks { get; set; }
        public int LocalDurationTicks { get; set; }
        public int LocalActivationDelayTicks { get; set; }
        public decimal SelectionTimeScale { get; set; }
        public decimal SteadyAttackFrequency { get; set; }
        public decimal SteadyFormationLossMultiplier { get; set; }
        public decimal AssaultAttackFrequency { get; set; }
        public decimal AssaultEngagementCostMultiplier { get; set; }
        public decimal AssaultFormationLossMultiplier { get; set; }
        public decimal FlankCavalryMoveCostMultiplier { get; set; }
        public decimal ReserveMoraleGain { get; set; }
        public int ReserveZoneCooldownTicks { get; set; }
    }

    public sealed class OrdersBalance
    {
        public decimal AuthorityMin { get; set; }
        public decimal AuthorityMax { get; set; }
        public decimal AuthorityInitial { get; set; }
        public decimal AuthorityPerEngagedTick { get; set; }
        public decimal AuthorityPerFirstEnemyRout { get; set; }
        public int SharedCooldownTicks { get; set; }
        public RallyBalance Rally { get; set; } = new RallyBalance();
        public BreakthroughBalance Breakthrough { get; set; } = new BreakthroughBalance();
        public FeintBalance Feint { get; set; } = new FeintBalance();
    }

    public sealed class RallyBalance
    {
        public decimal Cost { get; set; }
        public int CooldownTicks { get; set; }
        public int DurationTicks { get; set; }
        public decimal MoraleGain { get; set; }
        public decimal FormationRecoveryMultiplier { get; set; }
        public int MinorDisruptionClears { get; set; }
    }

    public sealed class BreakthroughBalance
    {
        public decimal Cost { get; set; }
        public int CooldownTicks { get; set; }
        public int DurationTicks { get; set; }
        public decimal FormationShockBonus { get; set; }
        public decimal FlankOrRearChargeMoraleShockBonus { get; set; }
        public decimal OtherHighlightMoraleShockBonus { get; set; }
        public decimal CasualtyMoraleShockMultiplier { get; set; }
    }

    public sealed class FeintBalance
    {
        public decimal Cost { get; set; }
        public int CooldownTicks { get; set; }
        public decimal MoraleShock { get; set; }
        public decimal FormationShock { get; set; }
        public int TargetCooldownTicks { get; set; }
        public decimal HoldingMinFormation { get; set; }
        public decimal HoldingEffectMultiplier { get; set; }
    }

    public sealed class OfficersBalance
    {
        public CommanderBalance Commander { get; set; } = new CommanderBalance();
        public VanguardBalance Vanguard { get; set; } = new VanguardBalance();
        public StrategistBalance Strategist { get; set; } = new StrategistBalance();
    }

    public sealed class CommanderBalance
    {
        public decimal ReferenceCommand { get; set; }
        public decimal InitialMoraleBase { get; set; }
        public decimal InitialMoralePerCommand { get; set; }
        public decimal InitialMoraleMin { get; set; }
        public decimal InitialMoraleMax { get; set; }
        public decimal StanceChangeLossBase { get; set; }
        public decimal StanceChangeCommandDivisor { get; set; }
        public decimal StanceChangeMultiplierMin { get; set; }
        public decimal StanceChangeMultiplierMax { get; set; }
    }

    public sealed class VanguardBalance
    {
        public decimal ReferenceValor { get; set; }
        public decimal FormationShockDivisor { get; set; }
        public decimal BonusMin { get; set; }
        public decimal BonusMax { get; set; }
    }

    public sealed class StrategistBalance
    {
        public decimal ReferenceStrategy { get; set; }
        public decimal FeintDivisor { get; set; }
        public decimal MultiplierMin { get; set; }
        public decimal MultiplierMax { get; set; }
    }

    public sealed class SpecializationsBalance
    {
        public decimal RatingBase { get; set; }
        public decimal RatingSpan { get; set; }
        public decimal FameMinRating { get; set; }
        public decimal PeakMinRating { get; set; }
        public int[] ComparisonRatings { get; set; } = Array.Empty<int>();
        public CavalrySpecializationBalance Cavalry { get; set; } = new CavalrySpecializationBalance();
        public IronWallSpecializationBalance IronWall { get; set; } = new IronWallSpecializationBalance();
    }

    public sealed class CavalrySpecializationBalance
    {
        public decimal ChargeMoraleShockBonusLow { get; set; }
        public decimal ChargeMoraleShockBonusHigh { get; set; }
        public decimal FameWindowFormationShockBonus { get; set; }
        public decimal PeakWindowFormationShockBonus { get; set; }
    }

    public sealed class IronWallSpecializationBalance
    {
        public decimal HoldingFormationLossReductionLow { get; set; }
        public decimal HoldingFormationLossReductionHigh { get; set; }
        public decimal ReformMinFormation { get; set; }
        public decimal ReformMaxFormation { get; set; }
        public int ReformPrepareTicks { get; set; }
        public decimal FameReform { get; set; }
        public decimal PeakReform { get; set; }
        public int ReformCharges { get; set; }
    }

    public sealed class AiBalance
    {
        public int DecisionIntervalTicks { get; set; }
        public decimal LocalAdvantageAbove { get; set; }
        public decimal LocalPressureBelow { get; set; }
        public decimal EnemyTiredBelow { get; set; }
        public int SustainedRangedPressureTicks { get; set; }
    }

    public sealed class OutcomeBalance
    {
        public int FieldTimeoutTicks { get; set; }
        public int DefaultDefenseTargetTicks { get; set; }
        public decimal CollapseAtOrBelowFraction { get; set; }
        public int CollapseHoldTicks { get; set; }
    }

    public sealed class PursuitBalance
    {
        public int MaxTicks { get; set; }
        public int ConfirmationTicks { get; set; }
        public decimal GuardSafeFraction { get; set; }
        public decimal GuardDangerFraction { get; set; }
        public int FlankDangerTicks { get; set; }
        public decimal EscapeSpeed { get; set; }
        public decimal NearEnemyRadius { get; set; }
        public int ChannelCount { get; set; }
        public decimal ExitControlRadius { get; set; }
        public int ControlHoldTicks { get; set; }
        public decimal EscapedCaptureChance { get; set; }
        public decimal RoutedGuardCaptureChance { get; set; }
        public decimal ContactCaptureChance { get; set; }
        public decimal EnclosedCaptureChance { get; set; }
        public decimal TrappedDeathChance { get; set; }
    }

    public sealed class CasualtySplitBalance
    {
        public CasualtyDistribution VictoryOrOrderlyWithdrawal { get; set; } = new CasualtyDistribution();
        public CasualtyDistribution EnclosedDefeat { get; set; } = new CasualtyDistribution();
        public CasualtyDistribution Other { get; set; } = new CasualtyDistribution();
        public decimal LightWoundFraction { get; set; }
        public decimal HeavyWoundFraction { get; set; }
    }

    public sealed class CasualtyDistribution
    {
        public decimal Dead { get; set; }
        public decimal Wounded { get; set; }
        public decimal Dispersed { get; set; }
        public decimal Captured { get; set; }
    }
}
