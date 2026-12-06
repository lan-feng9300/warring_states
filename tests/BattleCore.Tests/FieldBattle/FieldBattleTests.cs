using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using NUnit.Framework;
using WarringStates.BattleCore.FieldBattle;

namespace WarringStates.BattleCore.Tests.FieldBattle;

public sealed class FieldBattleTests
{
    private FieldRules rules = null!;

    [SetUp]
    public void Load()
    {
        rules = JsonConvert.DeserializeObject<FieldRules>(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "config", "balance_battle_v01.json")),
            new JsonSerializerSettings { MissingMemberHandling = MissingMemberHandling.Error })!;
    }

    private static SquadFixture Squad(string id, UnitType unit, int col = 2, int row = 3, int men = 1000) =>
        new() { Id = id, Unit = unit, Column = col, Row = row, Soldiers = men, Morale = 80,
            Energy = 85, Formation = 85, Training = 75 };

    private BattleInputSnapshot Input(SquadFixture[] left, SquadFixture[] right) => new()
    {
        BattleId = "field-test", RulesVersion = rules.Version, Seed = 1011,
        Player = new ArmyInput { CommanderId = "韩将", Stance = Stance.Assault, Squads = left },
        Enemy = new ArmyInput { CommanderId = "敌将", Stance = Stance.Assault, Squads = right }
    };

    private static BattleCommand Order(int tick, CommandType type, string? actor = null, string? target = null, Stance? stance = null) =>
        new() { Id = $"P/{tick}/{type}", Tick = tick, Side = BattleSide.Player, Type = type, SquadId = actor, TargetSquadId = target, Stance = stance };

    private static List<BattleEvent> Run(FieldBattleSimulation sim)
    {
        var events = new List<BattleEvent>();
        while (!sim.Complete) events.AddRange(sim.Advance(Array.Empty<BattleCommand>()).Events);
        return events;
    }

    private static string Hash(BattleResultReport r) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(r))));

    private void SmallField()
    {
        rules.Deployment.Cell = 1;
        rules.Deployment.RearInset = 1;
        rules.Deployment.Depth = 10;
    }

    [Test]
    public void WoodlandSlowsCavalryAndHidesItFromOrdersAndNpcTargeting()
    {
        var input = Input(new[] { Squad("c", UnitType.Cavalry) }, new[] { Squad("e", UnitType.Spear) });
        input.Enemy.Controller = AiTemplate.CentralBreakthrough;
        input.Woodland = new[] { new CoverPatch { Left=0, Right=24, Near=0, Far=27, SpeedFactor=.5m, AmbushTicks=6 } };
        var sim = new FieldBattleSimulation(rules, input);
        var rider = sim.Squads[0];
        var initialY = rider.Y;
        var issued = Order(1, CommandType.Charge, "e", "c");
        issued.Side = BattleSide.Enemy;
        var first = sim.Advance(new[] { issued });
        Assert.That(first.Events.Single(e => e.Type == "Rejected").Reason, Is.EqualTo("目标无效"));
        Assert.That(rider.Y - initialY, Is.EqualTo(rules.Units[(int)UnitType.Cavalry].Speed * .5m));
        for (int i=0; i<4; i++) sim.Advance(Array.Empty<BattleCommand>());
        Assert.That(rider.Concealed, Is.True);
        Assert.That(sim.Squads[1].TargetId, Is.Null);
        Assert.That(sim.LocalReadyAt(BattleSide.Enemy), Is.Zero);
    }

    [Test]
    public void CavalryLeavingWoodlandHitsExposedSideOnceEvenWithLowEnergy()
    {
        SmallField();
        var rider = Squad("r", UnitType.Cavalry, 0);
        rider.Energy = 0;
        var enemy = Squad("e", UnitType.Archer, 5);
        var input = Input(new[]{rider}, new[]{enemy});
        input.Enemy.Stance = Stance.Steady;
        input.Woodland = new[]{new CoverPatch{Left=0,Right=1,Near=0,Far=6,SpeedFactor=.8m,AmbushTicks=8}};
        var sim = new FieldBattleSimulation(rules,input);
        Assert.That(sim.Squads[0].Concealed, Is.True);
        var ambush = Run(sim).Where(e=>e.Type=="Cavalry" && e.Reason=="林地伏骑侧后突袭").ToArray();
        Assert.That(ambush.Length, Is.EqualTo(1));
        Assert.That(ambush[0].TargetSquadId, Is.EqualTo("e"));
    }

    [TestCase(0u)]
    [TestCase(1u)]
    [TestCase(4294967295u)]
    public void SavedRandomWordResumesExactStream(uint seed)
    {
        var rng = new BattleRandom(seed);
        for (int i = 0; i < 17; i++) rng.NextFraction();
        var restored = new BattleRandom(rng.State);
        for (int i = 0; i < 100; i++) Assert.That(restored.NextFraction(), Is.EqualTo(rng.NextFraction()));
    }

    [TestCase(AiTemplate.CentralBreakthrough, AiTemplate.FlankEnvelopment)]
    [TestCase(AiTemplate.FlankEnvelopment, AiTemplate.SteadyAttrition)]
    [TestCase(AiTemplate.SteadyAttrition, AiTemplate.BaitAndCounter)]
    [TestCase(AiTemplate.BaitAndCounter, AiTemplate.ReserveCounter)]
    [TestCase(AiTemplate.ReserveCounter, AiTemplate.CentralBreakthrough)]
    public void EveryTickAndFinalLedgerConserveAcrossControllers(AiTemplate left, AiTemplate right)
    {
        var input = Input(Enum.GetValues<UnitType>().Select((u, i) => Squad("a" + i, u, i, men: 997)).ToArray(),
            Enum.GetValues<UnitType>().Select((u, i) => Squad("b" + i, u, i, men: 1499)).ToArray());
        input.Player.Controller = left;
        input.Enemy.Controller = right;
        input.Commands = new[] { Order(1, CommandType.Charge, "a0", "b2") };
        var sim = new FieldBattleSimulation(rules, input);
        var lastLocal = new Dictionary<string, int>();
        int npcAccepted = 0;
        while (!sim.Complete)
        {
            var step = sim.Advance(Array.Empty<BattleCommand>());
            foreach (var e in step.Events.Where(e => e.Type == "Accepted" && e.ContributingCommandIds[0].StartsWith("npc/")))
            {
                npcAccepted++;
                Assert.That(step.Tick % 3, Is.Zero);
                if (e.Reason is "Charge" or "FallBack" or "Hold")
                {
                    var side = e.ContributingCommandIds[0].Split('/')[1];
                    if (lastLocal.TryGetValue(side, out int prev)) Assert.That(step.Tick - prev, Is.GreaterThanOrEqualTo(12));
                    lastLocal[side] = step.Tick;
                }
            }
            foreach (var s in sim.Squads)
            {
                Assert.That(s.Soldiers, Is.InRange(0, s.Initial));
                Assert.That(new[] { s.Morale, s.Formation, s.Energy }, Is.All.InRange(0m, 100m));
                Assert.That(s.X, Is.InRange(0m, rules.Deployment.Columns * rules.Deployment.Cell));
                Assert.That(s.Y, Is.InRange(0m, rules.Deployment.Depth));
            }
            foreach (var side in Enum.GetValues<BattleSide>())
                Assert.That(sim.Authority(side), Is.InRange(0m, rules.Command.AuthorityMax));
        }
        Assert.That(npcAccepted, Is.Positive);
        var report = sim.Report();
        Assert.That(report.ElapsedTicks - report.DecisionTick, Is.InRange(0, 10));
        foreach (var army in report.Armies)
        {
            Assert.That(army.CommanderRating, Is.InRange(0m, 10m));
            foreach (var s in army.Squads)
            {
                var pools = new[] { s.Returned, s.LightWounded, s.HeavyWounded, s.Dead, s.Captured, s.Escaped };
                Assert.That(pools, Is.All.GreaterThanOrEqualTo(0));
                Assert.That(pools.Sum(), Is.EqualTo(s.Initial));
            }
        }
        Assert.That(report.Timeline.Length, Is.LessThanOrEqualTo(3));
        Assert.That(report.Timeline.Select(e => e.Tick), Is.Ordered);
        Assert.That(Hash(FieldBattleSimulation.Delegate(rules, input)), Is.EqualTo(Hash(report)));
        Array.Reverse(input.Player.Squads);
        Assert.That(Hash(FieldBattleSimulation.Delegate(rules, input)), Is.EqualTo(Hash(report)));
    }

    [Test]
    public void ReportIsSeedSensitiveAndLiveCommandsMatchReplay()
    {
        var input = Input(new[] { Squad("a", UnitType.Shield) }, new[] { Squad("b", UnitType.Spear) });
        var order = Order(7, CommandType.Charge, "a", "b");
        var sim = new FieldBattleSimulation(rules, input);
        while (!sim.Complete) sim.Advance(sim.Tick == 6 ? new[] { order } : Array.Empty<BattleCommand>());
        input.Commands = new[] { order };
        Assert.That(Hash(FieldBattleSimulation.Delegate(rules, input)), Is.EqualTo(Hash(sim.Report())));
        input.Seed++;
        Assert.That(Hash(FieldBattleSimulation.Delegate(rules, input)), Is.Not.EqualTo(Hash(sim.Report())));
    }

    [Test]
    public void ArmySharedCooldownAndInvalidOrders()
    {
        var input = Input(new[] { Squad("a", UnitType.Spear), Squad("c", UnitType.Shield, 3) }, new[] { Squad("b", UnitType.Cavalry) });
        var sim = new FieldBattleSimulation(rules, input);
        var step = sim.Advance(new[] { Order(1, CommandType.Charge, "a", "missing"), Order(1, CommandType.Hold, "c"),
            Order(1, CommandType.FallBack, "a") });
        Assert.That(step.Events.Select(e => e.Type), Is.EqualTo(new[] { "Rejected", "Accepted", "Rejected" }));
        Assert.That(step.Events.First().Reason, Is.EqualTo("目标无效"));
        Assert.That(sim.LocalReadyAt(BattleSide.Player), Is.EqualTo(13));
        while (sim.Tick < 12) sim.Advance(Array.Empty<BattleCommand>());
        Assert.That(sim.Advance(new[] { Order(13, CommandType.FallBack, "a") }).Events[0].Type, Is.EqualTo("Accepted"));
    }

    [Test]
    public void ReserveBoostsOnPhysicalArrivalExactlyOnce()
    {
        var reserve = Squad("r", UnitType.Spear, 2, 0);
        reserve.Role = SquadRole.Reserve;
        var input = Input(new[] { Squad("a", UnitType.Shield), reserve }, new[] { Squad("b", UnitType.Spear) });
        input.Player.Stance = input.Enemy.Stance = Stance.Steady;
        input.Commands = new[] { Order(1, CommandType.DeployReserve, "r"), Order(8, CommandType.DeployReserve, "r") };
        var sim = new FieldBattleSimulation(rules, input);
        var events = Run(sim);
        var arrival = events.Single(e => e.Type == "ReserveArrival");
        Assert.That(arrival.Tick, Is.GreaterThan(1));
        Assert.That(arrival.MoraleDelta, Is.EqualTo(rules.Command.ReserveMorale));
        Assert.That(events.Any(e => e.Tick == 8 && e.Type == "Rejected"), Is.True);
    }

    [TestCase(1u)] [TestCase(15u)] [TestCase(999u)]
    public void FrontBraceCancelsEveryChargeEvenWithoutCounterEnergy(uint seed)
    {
        foreach (var energy in new[] { 0m, 85m })
        {
            var spear = Squad("s", UnitType.Spear);
            spear.Energy = energy;
            rules.Combat.IdleEnergy = 0;
            var input = Input(new[] { spear }, new[] { Squad("c", UnitType.Cavalry) });
            input.Player.Stance = Stance.Steady;
            input.Seed = seed;
            var sim = new FieldBattleSimulation(rules, input);
            var events = Run(sim);
            Assert.That(events.Count(e => e.Type == "ChargeBlocked"), Is.Positive);
            Assert.That(events.Any(e => e.Type == "Cavalry"), Is.False);
            Assert.That(events.Any(e => e.Type == "Spear"), Is.EqualTo(energy > 0));
            var counterLoss = sim.Squads[0].Soldiers;
            rules.Combat.ChargeMultiplier *= 10;
            var control = new FieldBattleSimulation(rules, input);
            Run(control);
            Assert.That(control.Squads[0].Soldiers, Is.EqualTo(counterLoss), "burst multiplier leaked through brace");
        }
    }

    [TestCase(false)] [TestCase(true)]
    public void CavalryNeedsFlankAndAWindow(bool flank)
    {
        var foe = Squad("f", UnitType.Spear);
        foe.Formation = 45;
        var input = Input(new[] { Squad("c", UnitType.Cavalry, 5) }, new[] { foe });
        rules.Combat.IdleFormation = 0;
        input.Player.Stance = flank ? Stance.Flank : Stance.Assault;
        input.Enemy.Stance = Stance.Steady;
        var events = Run(new FieldBattleSimulation(rules, input));
        Assert.That(events.Any(e => e.Type == "Cavalry"), Is.EqualTo(flank));
    }

    [TestCase(false)] [TestCase(true)]
    public void ShieldCoverStopsVolley(bool covered)
    {
        var input = Input(new[] { Squad("a", UnitType.Archer) }, new[] { Squad("b", covered ? UnitType.Shield : UnitType.Spear) });
        input.Enemy.Stance = Stance.Steady;
        var sim = new FieldBattleSimulation(rules, input);
        var target = sim.Squads.Single(s => s.Id == "b");
        int protectedHits = 0, volleys = 0;
        while (!sim.Complete)
        {
            bool coverIntact = covered && target.Formation >= rules.Combat.CoverFormation;
            int before = target.Soldiers;
            var tick = sim.Advance(Array.Empty<BattleCommand>());
            int fired = tick.Events.Count(e => e.Type == "Archer");
            if (coverIntact)
            {
                Assert.That(fired, Is.Zero, $"intact cover on tick {tick.Tick}");
                if (target.Soldiers < before) protectedHits++;
            }
            volleys += fired;
        }
        if (covered) Assert.That(protectedHits, Is.GreaterThan(rules.Highlights[(int)UnitType.Archer].Prepare));
        else Assert.That(volleys, Is.Positive);
    }

    [Test]
    public void ShieldPressuresWeakFrontalFormation()
    {
        SmallField();
        var foe = Squad("b", UnitType.Spear);
        foe.Formation = 40;
        var input = Input(new[] { Squad("a", UnitType.Shield) }, new[] { foe });
        var sim = new FieldBattleSimulation(rules, input);
        var presses = Run(sim).Where(e => e.Type == "Shield").ToArray();
        Assert.That(presses.Length, Is.Positive);
        Assert.That(presses.First().Tick, Is.GreaterThanOrEqualTo(rules.Highlights[1].Prepare));
        Assert.That(presses.First().FormationDelta, Is.Negative);
    }

    [TestCase(3, true)] [TestCase(2, false)]
    public void ThreeOccupiedChannelsAndThreeConsecutiveContactTicksDetermineCapture(int channels, bool captured)
    {
        SmallField();
        rules.End.CollapseHold = 1;
        rules.End.ExitRadius = 0.25m;
        rules.End.ContactRadius = 8;
        rules.End.ContactCapture = 0;
        rules.End.EscapeSpeed = 0.25m;
        rules.Units[1].Speed = 4;
        rules.Combat.DamageRate = 0;
        var prey = Squad("f", UnitType.Spear);
        prey.Morale = 0;
        var guards = Enumerable.Range(0, channels).Select(i => Squad("g" + i, UnitType.Shield, 2 * i)).ToArray();
        var input = Input(guards, new[] { prey });
        input.Player.Stance = input.Enemy.Stance = Stance.Steady;
        var sim = new FieldBattleSimulation(rules, input);
        var events = Run(sim);
        var r = sim.Report();
        Assert.That(r.Outcome, Is.EqualTo(BattleOutcome.PlayerVictory));
        Assert.That(r.DecisionTick, Is.EqualTo(1));
        Assert.That(r.Armies[1].Squads[0].Captured, Is.EqualTo(captured ? prey.Soldiers : 0));
        if (captured) Assert.That(events.Single(e => e.Type == "Enclosed").Tick, Is.EqualTo(5));
        else Assert.That(r.ElapsedTicks - r.DecisionTick, Is.EqualTo(10));
    }

    [Test]
    public void AlreadyExitedNeverEntersCapturePool()
    {
        SmallField();
        rules.Combat.DamageRate = 0;
        rules.End.ContactCapture = 1;
        rules.End.ContactRadius = rules.End.ExitRadius = 20;
        var rear = Squad("rear", UnitType.Spear, 0, 0);
        var front = Squad("front", UnitType.Spear, 1, 3);
        rear.Morale = front.Morale = 0;
        rules.End.CollapseHold = 3;
        var input = Input(new[] { Squad("guard", UnitType.Shield) }, new[] { rear, front });
        input.Player.Stance = input.Enemy.Stance = Stance.Steady;
        var sim = new FieldBattleSimulation(rules, input);
        Run(sim);
        var ledger = sim.Report().Armies[1].Squads.Single(s => s.Id == "rear");
        Assert.That(ledger.Flight, Is.EqualTo(FlightFate.Escaped));
        Assert.That(ledger.Captured, Is.Zero);
        Assert.That(ledger.Escaped, Is.EqualTo(rear.Soldiers));
        Assert.That(sim.Report().Armies[1].Squads.Single(s => s.Id == "front").Captured, Is.EqualTo(front.Soldiers));
    }

    [Test]
    public void TimeoutDrawAndSimultaneousCollapseSkipPursuit()
    {
        var input = Input(new[] { Squad("a", UnitType.Spear) }, new[] { Squad("b", UnitType.Spear) });
        input.Player.Stance = input.Enemy.Stance = Stance.Steady;
        var draw = FieldBattleSimulation.Delegate(rules, input);
        Assert.That((draw.Outcome, draw.ElapsedTicks), Is.EqualTo((BattleOutcome.Draw, 180)));
        input.Player.Squads[0].Morale = input.Enemy.Squads[0].Morale = 0;
        var collapse = FieldBattleSimulation.Delegate(rules, input);
        Assert.That((collapse.Outcome, collapse.ElapsedTicks), Is.EqualTo((BattleOutcome.Draw, rules.End.CollapseHold)));
    }

    [Test]
    public void OrdersSpendOnlyOnSuccessAndRespectBothTimers()
    {
        var input = Input(new[] { Squad("a", UnitType.Spear) }, new[] { Squad("b", UnitType.Spear) });
        input.Player.Stance = input.Enemy.Stance = Stance.Steady;
        rules.Command.AuthorityInitial = 100;
        var sim = new FieldBattleSimulation(rules, input);
        var first = sim.Advance(new[] { Order(1, CommandType.Feint, target: "no"), Order(1, CommandType.Rally, "a"),
            Order(1, CommandType.Feint, target: "b") });
        Assert.That(first.Events.Select(e => e.Type), Is.EqualTo(new[] { "Rejected", "Accepted", "Rejected" }));
        Assert.That(sim.Authority(BattleSide.Player), Is.EqualTo(65));
        Assert.That(sim.Squads[0].Morale, Is.EqualTo(92));
        while (sim.Tick < 6) sim.Advance(Array.Empty<BattleCommand>());
        var next = sim.Advance(new[] { Order(7, CommandType.Rally, "a"), Order(7, CommandType.Feint, target: "b") });
        Assert.That(next.Events.Select(e => e.Type), Is.EqualTo(new[] { "Rejected", "Accepted" }));
        Assert.That(sim.Squads[1].Morale, Is.EqualTo(65));
        while (sim.Tick < 12) sim.Advance(Array.Empty<BattleCommand>());
        Assert.That(sim.Advance(new[] { Order(13, CommandType.Breakthrough, "a") }).Events[0].Reason, Is.EqualTo("军威不足"));
        Assert.That(sim.Authority(BattleSide.Player), Is.EqualTo(30));
    }

    [Test]
    public void MidBattleCheckpointRoundtripIncludesLiveOrdersAndVerifiesRandomState()
    {
        var input = Input(new[] { Squad("a", UnitType.Shield) }, new[] { Squad("b", UnitType.Spear) });
        input.Commands = new[] { Order(23, CommandType.Hold, "a") };
        var sim = new FieldBattleSimulation(rules, input);
        while (sim.Tick < 61)
            sim.Advance(sim.Tick == 9 ? new[] { Order(10, CommandType.Charge, "a", "b") } : Array.Empty<BattleCommand>());
        var saved = JsonConvert.DeserializeObject<BattleCheckpoint>(JsonConvert.SerializeObject(sim.Save()))!;
        var resumed = FieldBattleSimulation.Restore(rules, input, saved);
        Assert.That(resumed.RandomState, Is.Not.EqualTo(input.Seed));
        Run(sim);
        Run(resumed);
        Assert.That(Hash(resumed.Report()), Is.EqualTo(Hash(sim.Report())));
        saved.RandomState++;
        Assert.Throws<ArgumentException>(() => FieldBattleSimulation.Restore(rules, input, saved));
    }

    [Test]
    public void BreakthroughAmplifiesOnlyARealHighlightDuringItsWindow()
    {
        SmallField();
        rules.Command.AuthorityInitial = 100;
        var victim = Squad("b", UnitType.Spear);
        victim.Formation = 55;
        var input = Input(new[] { Squad("a", UnitType.Shield) }, new[] { victim });
        var control = Run(new FieldBattleSimulation(rules, input)).First(e => e.Type == "Shield");
        input.Commands = new[] { Order(1, CommandType.Breakthrough, "a") };
        var enhanced = Run(new FieldBattleSimulation(rules, input)).First(e => e.Type == "Shield");
        Assert.That(enhanced.Tick, Is.EqualTo(control.Tick));
        Assert.That(enhanced.ContributingCommandIds, Does.Contain(input.Commands[0].Id));
        Assert.That(enhanced.FormationDelta, Is.EqualTo(control.FormationDelta * (1 + rules.Command.BreakthroughBonus)));
    }

    [Test]
    public void WithdrawOverridesStanceCooldownAndIsIrreversible()
    {
        var input = Input(new[] { Squad("a", UnitType.Spear) }, new[] { Squad("b", UnitType.Spear) });
        var sim = new FieldBattleSimulation(rules, input);
        var events = sim.Advance(new[] { Order(1, CommandType.SetStance, stance: Stance.Steady),
            Order(1, CommandType.SetStance, stance: Stance.Flank), Order(1, CommandType.SetStance, stance: Stance.Withdraw),
            Order(1, CommandType.SetStance, stance: Stance.Assault) }).Events;
        Assert.That(events.Select(e => e.Type), Is.EqualTo(new[] { "Accepted", "Rejected", "Accepted", "Rejected" }));
        Run(sim);
        Assert.That(sim.Report().Outcome, Is.EqualTo(BattleOutcome.EnemyVictory));
        Assert.That(sim.Report().Armies[0].Squads[0].Escaped, Is.EqualTo(1000));
    }

    [Test]
    public void SideContactInterruptsShieldPressure()
    {
        SmallField();
        rules.Deployment.MeleeRange = 3;
        rules.Units[(int)UnitType.Cavalry].Range = 3;
        var shield = Squad("shield", UnitType.Shield, 2, 3);
        var weak = Squad("weak", UnitType.Spear, 2, 3);
        weak.Formation = 40;
        var flank = Squad("rider", UnitType.Cavalry, 4, 3);
        var input = Input(new[] { shield }, new[] { weak, flank });
        input.Enemy.Stance = Stance.Flank;
        var sim = new FieldBattleSimulation(rules, input);
        int exposed = 0;
        while (!sim.Complete)
        {
            var events = sim.Advance(Array.Empty<BattleCommand>()).Events;
            var s = sim.Squads.Single(f => f.Id == "shield");
            var c = sim.Squads.Single(f => f.Id == "rider");
            decimal dx = Math.Abs(s.X - c.X), dy = c.Y - s.Y;
            if (c.Active && s.Active && dx + Math.Abs(dy) <= rules.Deployment.MeleeRange && (dy <= 0 || dx > dy))
            {
                exposed++;
                Assert.That(events.Any(e => e.Type == "Shield"), Is.False);
            }
        }
        Assert.That(exposed, Is.Positive);
    }

    [Test]
    public void SimultaneousLethalHitsSplitOddPoolsByLargestRemainder()
    {
        SmallField();
        rules.Combat.DamageRate = 100;
        var input = Input(new[] { Squad("a", UnitType.Shield, men: 7) }, new[] { Squad("b", UnitType.Spear, men: 7) });
        var report = FieldBattleSimulation.Delegate(rules, input);
        Assert.That((report.Outcome, report.ElapsedTicks), Is.EqualTo((BattleOutcome.Draw, 1)));
        foreach (var army in report.Armies)
        {
            var s = army.Squads.Single();
            Assert.That((s.Dead, s.LightWounded, s.HeavyWounded, s.Escaped, s.Captured, s.Returned),
                Is.EqualTo((2, 4, 0, 1, 0, 0)));
        }
    }

    [Test]
    public void TrappedSurvivorsAtDeadlinePartitionDeathAndEscapeOnce()
    {
        SmallField();
        rules.Combat.DamageRate = 0;
        rules.End.PursuitLimit = 1;
        rules.End.ExitRadius = rules.End.ContactRadius = 20;
        rules.End.ContactCapture = 0;
        rules.End.CollapseHold = 1;
        var prey = Squad("r", UnitType.Spear, men: 997);
        prey.Morale = 0;
        var input = Input(new[] { Squad("a", UnitType.Shield) }, new[] { prey });
        input.Player.Stance = input.Enemy.Stance = Stance.Steady;
        var r = FieldBattleSimulation.Delegate(rules, input);
        var s = r.Armies[1].Squads.Single();
        Assert.That((s.Captured, s.Dead, s.Escaped), Is.EqualTo((0, 99, 898)));
        Assert.That(r.ElapsedTicks - r.DecisionTick, Is.EqualTo(1));
    }

    [Test]
    public void RejectsOverlapsInvalidCellsOversizedArmiesAndRulesVersions()
    {
        var unit = Squad("a", UnitType.Spear);
        var input = Input(new[] { unit }, new[] { Squad("b", UnitType.Archer) });
        input.RulesVersion = "old";
        Assert.Throws<ArgumentException>(() => new FieldBattleSimulation(rules, input));
        input.RulesVersion = rules.Version;
        unit.Row = 4;
        Assert.Throws<ArgumentException>(() => new FieldBattleSimulation(rules, input));
        unit.Row = 3;
        input.Player.Squads = new[] { unit, Squad("c", UnitType.Archer) };
        Assert.Throws<ArgumentException>(() => new FieldBattleSimulation(rules, input));
        input.Player.Squads = Enumerable.Range(0, 9).Select(i => Squad("s" + i, UnitType.Spear, i % 6, i / 6)).ToArray();
        Assert.Throws<ArgumentException>(() => new FieldBattleSimulation(rules, input));
    }
}
