using Newtonsoft.Json;
using NUnit.Framework;
using WarringStates.BattleCore.FieldBattle;

namespace WarringStates.BattleCore.Tests.FieldBattle;

public class CommandBattleTests
{
    private FieldRules rules = null!;
    [SetUp]
    public void Load() => rules=JsonConvert.DeserializeObject<FieldRules>(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory,"config","balance_battle_v01.json")))!;

    private static SquadFixture Unit(string id,UnitType type,int col=2,int row=3,int n=1000) => new()
    {Id=id,Unit=type,Column=col,Row=row,Soldiers=n,Formation=90,Energy=90,Training=80,Morale=90};

    private BattleInputSnapshot Match(SquadFixture[] han,SquadFixture[] wei) => new()
    {
        CommandBattle=true,BattleId="command-test",RulesVersion=rules.Version,Seed=501,
        Player=new ArmyInput{CommanderId="A",Shape=ArmyFormation.Arrowhead,Stance=Stance.Assault,Squads=han},
        Enemy=new ArmyInput{CommanderId="B",Shape=ArmyFormation.Arrowhead,Stance=Stance.Assault,Squads=wei}
    };

    [Test]
    public void MusterEnforcesWholeArmyAndSharedTroopStock()
    {
        var a=Unit("a",UnitType.Spear,n:650);var b=Unit("b",UnitType.Spear,3,n:351);
        var input=Match(new[]{a,b},new[]{Unit("e",UnitType.Archer)});
        input.Player.Stock=new MusterStock{Available=new[]{1000,1000,1000,1000},Limit=1500};
        Assert.Throws<ArgumentException>(()=>new FieldBattleSimulation(rules,input));
        b.Soldiers=350;
        Assert.DoesNotThrow(()=>new FieldBattleSimulation(rules,input));
        input.Player.Stock.Limit=999;
        Assert.Throws<ArgumentException>(()=>new FieldBattleSimulation(rules,input));
        input.Player.Stock.Limit=1500;
        input.Player.Shape=ArmyFormation.None;
        Assert.Throws<ArgumentException>(()=>new FieldBattleSimulation(rules,input));
        input.Player.Shape=ArmyFormation.Ring;b.FacingOctant=8;
        Assert.Throws<ArgumentException>(()=>new FieldBattleSimulation(rules,input));
    }

    private int OpeningLoss(ArmyFormation attack,ArmyFormation defense,int col,int face=0)
    {
        rules.Units[(int)UnitType.Archer].Range=100;
        var s=Unit("archer",UnitType.Archer,col,n:100000);
        var f=Unit("spear",UnitType.Spear,col,n:100000);f.FacingOctant=face;
        var input=Match(new[]{s},new[]{f});input.Player.Shape=attack;input.Enemy.Shape=defense;
        input.Player.Stance=input.Enemy.Stance=Stance.Steady;
        var sim=new FieldBattleSimulation(rules,input);sim.Advance(Array.Empty<BattleCommand>());
        return f.Soldiers-sim.Squads[1].Soldiers;
    }
    [Test]
    public void FormationModifiersAffectTheActualDamageLedger()
    {
        int neutral=OpeningLoss(ArmyFormation.Ring,ArmyFormation.Arrowhead,2);
        void Ratio(int loss,decimal expected)=>Assert.That(loss,Is.EqualTo(neutral*expected).Within(2));
        Ratio(OpeningLoss(ArmyFormation.Arrowhead,ArmyFormation.Arrowhead,2),1.20m);
        Ratio(OpeningLoss(ArmyFormation.CraneWing,ArmyFormation.Arrowhead,0),1.15m);
        Ratio(OpeningLoss(ArmyFormation.CraneWing,ArmyFormation.Arrowhead,2),1m);
        Ratio(OpeningLoss(ArmyFormation.Ring,ArmyFormation.CraneWing,2),1m/.80m);
        Ratio(OpeningLoss(ArmyFormation.Ring,ArmyFormation.Ring,2),1m/1.20m);
        Ratio(OpeningLoss(ArmyFormation.Ring,ArmyFormation.Arrowhead,2,4),1.35m);
    }

    [Test]
    public void ArcherPresentationEventUsesActualReachAcrossFormationFronts()
    {
        var input=Match(new[]{Unit("archer",UnitType.Archer)},new[]{Unit("defender",UnitType.Shield)});
        input.Player.Stance=input.Enemy.Stance=Stance.Steady;
        // Centers are 36 units apart, but the edges are 32.8 units apart.
        rules.Units[(int)UnitType.Archer].Range=33;
        var shot=new FieldBattleSimulation(rules,input).Advance(Array.Empty<BattleCommand>()).Events.Single(e=>e.Type=="ArrowVolley");
        Assert.That((shot.SourceSquadId,shot.TargetSquadId),Is.EqualTo(("archer","defender")));
        rules.Units[(int)UnitType.Archer].Range=32;
        var miss=new FieldBattleSimulation(rules,input).Advance(Array.Empty<BattleCommand>());
        Assert.That(miss.Events.Any(e=>e.Type=="ArrowVolley"),Is.False);
    }

    [TestCase(10)]
    [TestCase(2000)]
    public void MixedArrowHitsAttributeOnlySettledLosses(int defenders)
    {
        rules.Units[(int)UnitType.Archer].Range=100;
        var input=Match(new[]{Unit("left",UnitType.Archer,1,n:3000),Unit("right",UnitType.Archer,3,n:3000)},
            new[]{Unit("target",UnitType.Shield,n:defenders)});
        input.Player.Stance=input.Enemy.Stance=Stance.Steady;
        var sim=new FieldBattleSimulation(rules,input);
        sim.Advance(Array.Empty<BattleCommand>());
        Assert.That(sim.LastImpacts.Select(h=>h.Source),Is.EquivalentTo(new[]{"left","right"}));
        Assert.That(sim.LastImpacts.All(h=>h.Kind==ImpactKind.Arrow && h.Target=="target" && h.Lost>0),Is.True);
        Assert.That(sim.LastImpacts.Sum(h=>h.Lost),Is.EqualTo(defenders-sim.Squads.Last().Soldiers));
        if(defenders==10)Assert.That(sim.LastImpacts.Sum(h=>h.Lost),Is.EqualTo(10));
    }

    [TestCase(UnitType.Archer,"CavalryContact")]
    [TestCase(UnitType.Spear,"ChargeBlocked")]
    public void DirectedCavalryChargeAcceleratesAndResolvesContact(UnitType defender,string expected)
    {
        var input=Match(new[]{Unit("horse",UnitType.Cavalry)},new[]{Unit("foe",defender)});
        input.Player.Stance=input.Enemy.Stance=Stance.Steady;
        var sim=new FieldBattleSimulation(rules,input);
        var order=new BattleCommand{Id="charge",Tick=1,Side=BattleSide.Player,Type=CommandType.Charge,SquadId="horse",TargetSquadId="foe"};
        sim.Advance(new[]{order});
        var horse=sim.Squads[0];decimal start=horse.Y;
        var events=new List<BattleEvent>(sim.Advance(Array.Empty<BattleCommand>()).Events);
        Assert.That(horse.DirectedCharge,Is.True);
        Assert.That(horse.Y-start,Is.GreaterThan(rules.Units[(int)UnitType.Cavalry].Speed));
        for(int i=0;i<rules.Command.LocalDuration-1;i++)events.AddRange(sim.Advance(Array.Empty<BattleCommand>()).Events);
        Assert.That(events.Count(e=>e.Type==expected),Is.EqualTo(1));
        if(defender==UnitType.Spear)Assert.That(events.Any(e=>e.Type=="CavalryContact"),Is.False);
        Assert.That(horse.DirectedCharge,Is.False);
    }

    [Test]
    public void OrderedWoodlandSortieGetsExactlyTwoBoostedMovementTicks()
    {
        var input=Match(new[]{Unit("horse",UnitType.Cavalry)},new[]{Unit("foe",UnitType.Shield)});
        input.Player.Stance=input.Enemy.Stance=Stance.Steady;
        input.Woodland=new[]{new CoverPatch{Left=8,Right=12,Near=13,Far=16,SpeedFactor=.65m,AmbushTicks=8}};
        var sim=new FieldBattleSimulation(rules,input);var rider=sim.Squads[0];
        Assert.That(rider.Concealed,Is.True);
        sim.Advance(new[]{new BattleCommand{Id="sortie",Tick=1,Side=BattleSide.Player,Type=CommandType.Charge,SquadId="horse",TargetSquadId="foe"}});
        var sprint=rules.Units[(int)UnitType.Cavalry].Speed*rules.Tactics.CavalrySprint;
        for(int i=0;i<3;i++){
            var previous=rider.Y;var step=sim.Advance(Array.Empty<BattleCommand>());
            Assert.That(step.Events.Count(e=>e.Type=="ForestSortie"),Is.EqualTo(i==0?1:0));
            Assert.That(rider.ForestSortie,Is.EqualTo(i<2));
            Assert.That(rider.Y-previous,Is.EqualTo(sprint*(i<2?rules.Tactics.AmbushSpeed:1)*(i==0?.65m:1)));
            Assert.That(rider.Concealed,Is.False);
        }
    }

    [Test]
    public void RingSlowsActualAdvance()
    {
        decimal Move(ArmyFormation shape){
            var input=Match(new[]{Unit("a",UnitType.Shield)},new[]{Unit("b",UnitType.Shield)});
            input.Player.Shape=shape;var sim=new FieldBattleSimulation(rules,input);
            decimal start=sim.Squads[0].Y;sim.Advance(Array.Empty<BattleCommand>());return sim.Squads[0].Y-start;
        }
        Assert.That(Move(ArmyFormation.Ring),Is.EqualTo(Move(ArmyFormation.Arrowhead)*.6m));
    }

    [Test]
    public void FastColumnsCannotPassThroughEachOtherAndPushDependsOnStrength()
    {
        rules.Units[(int)UnitType.Shield].Speed=12;rules.Combat.DamageRate=0;
        var input=Match(new[]{Unit("a",UnitType.Shield,n:2400)},new[]{Unit("b",UnitType.Shield,n:600)});
        var sim=new FieldBattleSimulation(rules,input);
        decimal? contact=null;decimal last=0;
        for(int i=0;i<12;i++){
            sim.Advance(Array.Empty<BattleCommand>());var a=sim.Squads[0];var b=sim.Squads[1];
            Assert.That(b.Y-a.Y,Is.GreaterThanOrEqualTo(2*rules.Tactics.HalfDepth));
            if(b.Y-a.Y==2*rules.Tactics.HalfDepth){contact??=b.Y;last=b.Y;}
        }
        Assert.That(contact,Is.Not.Null);Assert.That(last,Is.GreaterThan(contact!.Value));
    }

    [Test]
    public void BatteryImpactUsesFixedFlightDelayAndRestoresMidFlight()
    {
        var input=Match(new[]{Unit("crew",UnitType.Shield,2,0)},new[]{Unit("f",UnitType.Shield)});
        input.Player.BatteryCrewId="crew";input.Enemy.Stance=Stance.Steady;rules.Combat.DamageRate=0;
        var sim=new FieldBattleSimulation(rules,input);
        var launch=sim.Advance(Array.Empty<BattleCommand>());
        Assert.That(launch.Events.Any(e=>e.Type=="StoneLaunch"),Is.True);
        var replay=FieldBattleSimulation.Restore(rules,input,sim.Save());
        while(sim.Tick<launch.Tick+rules.Tactics.StoneFlight){
            Assert.That(sim.Squads[1].Soldiers,Is.EqualTo(1000));
            var r=sim.Advance(Array.Empty<BattleCommand>());replay.Advance(Array.Empty<BattleCommand>());
            if(sim.Tick==3)Assert.That(r.Events.Any(e=>e.Type=="StoneImpact"),Is.True);
        }
        var hit=sim.LastImpacts.Single();
        Assert.That((hit.Kind,hit.Target,hit.Source,hit.Lost),Is.EqualTo((ImpactKind.Stone,"f","crew",1000-sim.Squads[1].Soldiers)));
        Assert.That(replay.LastImpacts.Single(),Is.EqualTo(hit));
        Assert.That(sim.Squads[1].Soldiers,Is.LessThan(1000));
        Assert.That(replay.Squads[1].Soldiers,Is.EqualTo(sim.Squads[1].Soldiers));
    }

    [Test]
    public void FullBattleMaintainsFootprintsConservesTroopsAndReplaysLiveOrders()
    {
        var input=Match(new[]{Unit("hs",UnitType.Shield,1),Unit("hc",UnitType.Cavalry,3),Unit("ha",UnitType.Archer,2,0)},
            new[]{Unit("ws",UnitType.Spear,1),Unit("wc",UnitType.Cavalry,3),Unit("wa",UnitType.Archer,2,0)});
        input.Player.BatteryCrewId="ha";input.Enemy.BatteryCrewId="wa";
        input.Player.Shape=ArmyFormation.CraneWing;input.Enemy.Controller=AiTemplate.CentralBreakthrough;
        var sim=new FieldBattleSimulation(rules,input);
        var order=new BattleCommand{Id="player-6",Tick=6,Type=CommandType.Charge,Side=BattleSide.Player,SquadId="hc",TargetSquadId="wa"};
        while(!sim.Complete){
            var step=sim.Advance(sim.Tick==5?new[]{order}:Array.Empty<BattleCommand>());
            if(step.Outcome.HasValue)continue;
            var ranks=sim.Squads.Where(s=>s.Active).ToArray();
            for(int i=0;i<ranks.Length;i++)for(int j=i+1;j<ranks.Length;j++){
                var a=ranks[i];var b=ranks[j];
                Assert.That(Math.Abs(a.X-b.X)>=2*rules.Tactics.HalfWidth-0.0000001m ||
                    Math.Abs(a.Y-b.Y)>=2*rules.Tactics.HalfDepth-0.0000001m,Is.True,$"Tick {sim.Tick}: {a.Id}, {b.Id}");
            }
        }
        var final=sim.Report();
        foreach(var army in final.Armies)foreach(var s in army.Squads)
            Assert.That(s.Returned+s.LightWounded+s.HeavyWounded+s.Dead+s.Escaped+s.Captured,Is.EqualTo(s.Initial));
        input.Commands=new[]{order};
        Assert.That(JsonConvert.SerializeObject(FieldBattleSimulation.Delegate(rules,input)),Is.EqualTo(JsonConvert.SerializeObject(final)));
    }

    [Test]
    public void AnUncrewedImpactPointCanBeEvaded()
    {
        var input=Match(new[]{Unit("crew",UnitType.Shield,2,0)},new[]{Unit("runner",UnitType.Cavalry)});
        input.Player.BatteryCrewId="crew";rules.Combat.DamageRate=0;
        rules.Tactics.StoneRadius=1;rules.Units[(int)UnitType.Cavalry].Speed=3;
        var sim=new FieldBattleSimulation(rules,input);
        var events=new List<BattleEvent>();for(int i=0;i<3;i++)events.AddRange(sim.Advance(Array.Empty<BattleCommand>()).Events);
        Assert.That(sim.LastImpacts,Is.Empty);
        Assert.That(events.Any(e=>e.Type=="StoneImpact"),Is.True);
        Assert.That(sim.Squads[1].Soldiers,Is.EqualTo(1000));
    }
    [Test]
    public void ShortCrewScalesProjectileAtLaunchOnEitherSide()
    {
        int FirstImpact(int crew, bool enemy)
        {
            var battery=Unit("battery",UnitType.Archer,n:crew);
            var target=Unit("target",UnitType.Shield);
            var b=Match(new[]{enemy?target:battery},new[]{enemy?battery:target});
            (enemy?b.Enemy:b.Player).BatteryCrewId=battery.Id;
            b.Player.Stance=b.Enemy.Stance=Stance.Steady;
            var sim=new FieldBattleSimulation(rules,b);
            for(int i=0;i<=rules.Tactics.StoneFlight;i++)sim.Advance(Array.Empty<BattleCommand>());
            return sim.LastImpacts.Single(h=>h.Kind==ImpactKind.Stone).Lost;
        }
        foreach(bool enemy in new[]{false,true}){
            int full=FirstImpact(rules.Tactics.FullStoneCrew,enemy);
            Assert.That(FirstImpact(7,enemy),Is.EqualTo(full*7m/rules.Tactics.FullStoneCrew).Within(1));
        }
    }

    [Test]
    public void CloseContactRevealsRanksAtWoodlandEdge()
    {
        var b=Match(new[]{Unit("spear",UnitType.Spear)},new[]{Unit("rider",UnitType.Cavalry)});
        b.Woodland=new[]{new CoverPatch{Left=8,Right=12,Near=22,Far=36,SpeedFactor=.65m,AmbushTicks=8}};
        var sim=new FieldBattleSimulation(rules,b);
        var attackers=new HashSet<string>();
        while(!sim.Complete){
            sim.Advance(Array.Empty<BattleCommand>());
            foreach(var hit in sim.LastImpacts)attackers.Add(hit.Source);
        }
        Assert.That(attackers,Is.EquivalentTo(new[]{"rider","spear"}));
    }

    [Test]
    public void RearRankFindsAFreeLaneBehindAStationaryFriendlyBattery()
    {
        var b=Match(new[]{Unit("crew",UnitType.Archer),Unit("rear",UnitType.Spear,row:2)},
            new[]{Unit("enemy",UnitType.Shield)});
        b.Player.BatteryCrewId="crew";b.Enemy.Stance=Stance.Steady;
        var sim=new FieldBattleSimulation(rules,b);
        var rear=sim.Squads.Single(s=>s.Id=="rear");
        var initialX=rear.X;
        bool bypassed=false,attacked=false;
        while(!sim.Complete){
            sim.Advance(Array.Empty<BattleCommand>());
            bypassed|=Math.Abs(rear.X-initialX)>=2*rules.Tactics.HalfWidth;
            attacked|=sim.LastImpacts.Any(h=>h.Source==rear.Id);
        }
        Assert.That(bypassed && attacked,Is.True);
    }

    [TestCase(BattleSide.Player,BattleOutcome.PlayerVictory)]
    [TestCase(BattleSide.Enemy,BattleOutcome.EnemyVictory)]
    public void DefensiveDeadlineRequiresAnEligibleDefender(BattleSide defender,BattleOutcome expected)
    {
        var b=Match(new[]{Unit("a",UnitType.Spear)},new[]{Unit("b",UnitType.Spear)});
        b.Defender=defender;b.DefenseTargetTicks=rules.End.CollapseHold;
        b.Player.Stance=b.Enemy.Stance=Stance.Steady;
        Assert.That(FieldBattleSimulation.Delegate(rules,b).Outcome,Is.EqualTo(expected));
        b.Enemy.Squads[0].Morale=b.Player.Squads[0].Morale=0;
        Assert.That(FieldBattleSimulation.Delegate(rules,b).Outcome,Is.EqualTo(BattleOutcome.Draw));
    }

    [Test]
    public void RoutedOrExitedRankCannotDealNewOrdinaryHits()
    {
        rules.Units[(int)UnitType.Archer].Range=100;
        var b=Match(new[]{Unit("archer",UnitType.Archer),Unit("support",UnitType.Spear,0)},new[]{Unit("target",UnitType.Shield)});
        b.Player.Squads[0].Morale=1;
        b.Player.Stance=b.Enemy.Stance=Stance.Steady;
        var sim=new FieldBattleSimulation(rules,b);
        sim.Advance(Array.Empty<BattleCommand>());
        var archer=sim.Squads.Single(s=>s.Id=="archer");
        Assert.That(archer.Routed,Is.True);
        while(!sim.Complete){
            sim.Advance(Array.Empty<BattleCommand>());
            Assert.That(sim.LastImpacts.Any(h=>h.Source==archer.Id),Is.False);
        }
        Assert.That(archer.Flight,Is.EqualTo(FlightFate.Escaped));
    }


    [TestCase(1013u)]
    [TestCase(1014u)]
    [TestCase(1015u)]
    public void FrozenXinzhengArrivalRewardsClosingTheRange(uint seed)
    {
        var header=JsonConvert.DeserializeObject<Newtonsoft.Json.Linq.JObject>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"config","xinzheng-baseline.json")),
            new JsonSerializerSettings{FloatParseHandling=FloatParseHandling.Decimal})!;
        var input=header["input"]!.ToObject<BattleInputSnapshot>()!;
        rules.Units[(int)UnitType.Archer].Range=(decimal)header["rules"]!["Units"]![(int)UnitType.Archer]!["Range"]!;
        input.RulesVersion=rules.Version;input.Seed=seed;
        Assert.That((input.Player.Squads.Sum(s=>s.Soldiers),input.Enemy.Squads.Sum(s=>s.Soldiers)),Is.EqualTo((2500,700)));
        var held=FieldBattleSimulation.Delegate(rules,input);
        input.Commands=new[]{new BattleCommand{Id="advance",Tick=1,Type=CommandType.SetStance,Stance=Stance.Assault}};
        var pushed=FieldBattleSimulation.Delegate(rules,input);
        Assert.That(pushed.Armies[1].Squads.Sum(s=>s.Returned),Is.LessThan(held.Armies[1].Squads.Sum(s=>s.Returned)));
        Assert.That(pushed.DecisionTick,Is.LessThan(held.DecisionTick));
    }

    [Test]
    public void WithdrawingCommanderEntersPursuitWithHisSurvivingGuard()
    {
        var b=Match(new[]{Unit("rider",UnitType.Cavalry)},new[]{Unit("guard",UnitType.Shield)});
        b.Enemy.CommanderGuardId="guard";
        b.Commands=new[]{new BattleCommand{Id="retire",Tick=35,Side=BattleSide.Enemy,Type=CommandType.SetStance,Stance=Stance.Withdraw}};
        var r=FieldBattleSimulation.Delegate(rules,b);
        Assert.That(r.DecisionTick,Is.EqualTo(35));
        Assert.That(r.ElapsedTicks,Is.GreaterThan(r.DecisionTick));
        Assert.That(r.Armies[1].CommanderFlight,Is.EqualTo(r.Armies[1].Squads.Single().Flight));
        Assert.That(r.Armies[1].CommanderFlight,Is.Not.EqualTo(FlightFate.None));
    }

    [TestCase(UnitType.Spear)] [TestCase(UnitType.Shield)]
    [TestCase(UnitType.Archer)] [TestCase(UnitType.Cavalry)]
    public void VisibleOpportunityCanLeadToItsOwnHighlight(UnitType unit)
    {
        foreach (uint seed in new uint[]{1011,1012,1013})
        {
            var actor = Unit("actor",unit,unit == UnitType.Cavalry ? 0 : 2);
            var enemy = Unit("enemy",unit == UnitType.Spear ? UnitType.Cavalry : UnitType.Archer);
            enemy.Formation = 48;
            var input = Match(new[]{actor},new[]{enemy});
            input.Seed = seed;
            input.Enemy.Stance = unit == UnitType.Spear ? Stance.Assault : Stance.Steady;
            input.Player.Stance = unit == UnitType.Cavalry ? Stance.Flank :
                unit == UnitType.Spear ? Stance.Steady : Stance.Assault;
            rules.Combat.IdleFormation = 0;
            rules.Combat.DamageRate = 0;
            var sim = new FieldBattleSimulation(rules,input);
            int? preview = null;
            bool followed = false;
            while (!sim.Complete)
            {
                var step = sim.Advance(Array.Empty<BattleCommand>());
                if (preview.HasValue && step.Events.Any(e=>e.Type==unit.ToString() && e.SourceSquadId=="actor" && e.TargetSquadId=="enemy"))
                    followed = true;
                var cue = sim.Opportunity(BattleSide.Player);
                if (cue != null && preview == null) preview = sim.Tick;
            }
            Assert.That(preview,Is.Not.Null,$"no advance cue for {unit} at seed {seed}");
            Assert.That(followed,Is.True,$"no subsequent highlight for {unit} at seed {seed}");
        }
    }

    [Test]
    public void OpeningOrderProducesImmediateAnchoredClipAndReplaysIdentically()
    {
        rules.Units[(int)UnitType.Archer].Range=100;
        var input=Match(new[]{Unit("archer",UnitType.Archer)},new[]{Unit("foot",UnitType.Spear)});
        var sim=new FieldBattleSimulation(rules,input);
        sim.Advance(Array.Empty<BattleCommand>());
        var cue=sim.Opportunity(BattleSide.Player)!;
        Assert.That(cue.Remaining,Is.EqualTo(3));
        Assert.That((cue.TargetId,cue.FocusX,cue.FocusY),Is.EqualTo(("foot",cue.Target.X,cue.Target.Y)));
        var order=new BattleCommand{Id="opening",Tick=sim.Tick+1,Side=BattleSide.Player,
            Type=cue.Recommended,SquadId=cue.Actor.Id,TargetSquadId=cue.TargetId};
        var committed=sim.Advance(new[]{order});
        Assert.That(committed.DirectorEvents.Single(e=>e.SourceId=="archer").CutIn,Is.True);
        var restored=FieldBattleSimulation.Restore(rules,input,sim.Save());
        var trace=new Dictionary<int,(decimal x,decimal y)>();
        while(!sim.Complete){
            trace[sim.Tick]=(sim.Squads[1].X,sim.Squads[1].Y);
            sim.Advance(Array.Empty<BattleCommand>());restored.Advance(Array.Empty<BattleCommand>());
        }
        var report=sim.Report();var clip=report.Clips.First();
        var json=JsonConvert.SerializeObject(report);
        var reader=new JsonSerializerSettings{FloatParseHandling=FloatParseHandling.Decimal};
        Assert.That(JsonConvert.SerializeObject(JsonConvert.DeserializeObject<BattleResultReport>(json,reader)),Is.EqualTo(json));
        Assert.That(clip.Frames.Length,Is.GreaterThan(1));
        Assert.That((clip.Event.SourceId,clip.Event.TargetId),Is.EqualTo(("archer","foot")));
        foreach(var frame in clip.Frames.Where(f=>trace.ContainsKey(f.Tick)))
            Assert.That((frame.TargetX,frame.TargetY),Is.EqualTo(trace[frame.Tick]));
        Assert.That(clip.Event.Caption,Does.Not.Match(@"[+-]\d|士气|阵型"));
        Assert.That(JsonConvert.SerializeObject(restored.Report()),Is.EqualTo(JsonConvert.SerializeObject(report)));
    }

    [TestCase(true,OpeningKind.IsolatedCommander)]
    [TestCase(false,OpeningKind.ExposedArchers)]
    public void GeometricOpeningExpiresWithoutConsumingRandomness(bool isolated,OpeningKind kind)
    {
        rules.Units[(int)UnitType.Archer].Range=100;
        rules.Highlights[(int)UnitType.Archer].Prepare=20;
        var input=Match(new[]{Unit("archer",UnitType.Archer)},new[]{Unit("guard",UnitType.Archer)});
        if(isolated)input.Enemy.CommanderGuardId="guard";
        var sim=new FieldBattleSimulation(rules,input);
        for(int remaining=3;remaining>=1;remaining--){
            sim.Advance(Array.Empty<BattleCommand>());
            uint before=sim.RandomState;
            var cue=sim.Opportunity(BattleSide.Player)!;
            Assert.That((cue.Kind,cue.Remaining),Is.EqualTo((kind,remaining)));
            Assert.That(sim.RandomState,Is.EqualTo(before));
        }
        sim.Advance(Array.Empty<BattleCommand>());
        Assert.That(sim.Opportunity(BattleSide.Player),Is.Null);
    }

    [Test]
    public void RoutedGuardAndOverwhelmingOrganizedStrengthTriggerBoundedPursuit()
    {
        var guard=Unit("guard",UnitType.Spear);guard.Morale=1;
        var input=Match(new[]{Unit("lead",UnitType.Cavalry,n:5000)},new[]{guard,Unit("wing",UnitType.Spear,4)});
        input.Enemy.CommanderGuardId="guard";
        var sim=new FieldBattleSimulation(rules,input);
        var step=sim.Advance(Array.Empty<BattleCommand>());
        Assert.That(step.Outcome,Is.EqualTo(BattleOutcome.PlayerVictory));
        Assert.That(step.DirectorEvents.Single(e=>e.Kind==DirectorKind.Encirclement).TargetId,Is.EqualTo("guard"));
        while(!sim.Complete)sim.Advance(Array.Empty<BattleCommand>());
        var report=sim.Report();
        Assert.That(report.ElapsedTicks-report.DecisionTick,Is.LessThanOrEqualTo(8));
        foreach(var squad in report.Armies.SelectMany(a=>a.Squads))
            Assert.That(squad.Returned+squad.LightWounded+squad.HeavyWounded+squad.Dead+squad.Captured+squad.Escaped,Is.EqualTo(squad.Initial));
    }

    [Test]
    public void NearbyRoutsPropagateOneTickAtATimeAndChooseOneSource()
    {
        var first = Unit("A",UnitType.Shield,0);
        var also = Unit("B",UnitType.Shield,0,2);
        var middle = Unit("C",UnitType.Shield,1);
        var far = Unit("D",UnitType.Shield,2);
        first.Morale=also.Morale=10;
        middle.Morale=rules.Combat.RoutBelow+1;
        var input=Match(new[]{first,also,middle,far},new[]{Unit("E",UnitType.Spear)});
        input.Player.Stance=input.Enemy.Stance=Stance.Steady;
        var sim=new FieldBattleSimulation(rules,input);
        var opening=sim.Advance(Array.Empty<BattleCommand>());
        Assert.That(opening.Events.Count(e=>e.Type=="Rout"),Is.EqualTo(2));
        Assert.That(opening.Events.Any(e=>e.Type=="Panic"),Is.False);
        var second=sim.Advance(Array.Empty<BattleCommand>());
        Assert.That(second.DirectorEvents.Single(e=>e.Kind==DirectorKind.DominoRout).TargetId,Is.EqualTo("C"));
        var shock=second.Events.Single(e=>e.Type=="Panic");
        Assert.That((shock.SourceSquadId,shock.TargetSquadId,shock.MoraleDelta),
            Is.EqualTo(("A","C",-rules.Opportunities!.PanicMorale)));
        Assert.That(second.Events.Any(e=>e.Type=="Rout" && e.SourceSquadId=="C"),Is.True);
        var third=sim.Advance(Array.Empty<BattleCommand>());
        Assert.That(third.Events.Single(e=>e.Type=="Panic").TargetSquadId,Is.EqualTo("D"));
    }

    [Test]
    public void ReserveReachesShakenLineBeforeBoostingIt()
    {
        var reserve=Unit("R",UnitType.Cavalry,0,0);
        reserve.Role=SquadRole.Reserve;
        var weak=Unit("W",UnitType.Shield,4);weak.Morale=35;
        var input=Match(new[]{reserve,Unit("N",UnitType.Spear,0,1),weak},new[]{Unit("E",UnitType.Spear)});
        input.Player.Stance=input.Enemy.Stance=Stance.Steady;
        input.Commands=new[]{new BattleCommand{Id="support",Tick=1,Type=CommandType.DeployReserve,SquadId="R"}};
        var sim=new FieldBattleSimulation(rules,input);
        var arrivals=new List<BattleEvent>();
        while(!sim.Complete)arrivals.AddRange(sim.Advance(Array.Empty<BattleCommand>()).Events.Where(e=>e.Type=="ReserveArrival"));
        Assert.That(arrivals.Select(e=>e.TargetSquadId),Is.EqualTo(new[]{"W"}));
        Assert.That(arrivals[0].Tick,Is.GreaterThan(1));
    }

    [Test]
    public void PursuitOrderMovesFootFormationTowardTheExposedGuard()
    {
        var input=Match(new[]{Unit("foot",UnitType.Shield,0)},new[]{Unit("guard",UnitType.Cavalry,5)});
        input.Enemy.CommanderGuardId="guard";
        input.Commands=new[]{new BattleCommand{Tick=1,Id="retreat",Side=BattleSide.Enemy,
            Type=CommandType.SetStance,Stance=Stance.Withdraw}};
        var sim=new FieldBattleSimulation(rules,input);
        sim.Advance(Array.Empty<BattleCommand>());
        Assert.That(sim.ExposedCommander(BattleSide.Player)?.Id,Is.EqualTo("guard"));
        var order=new BattleCommand{Tick=2,Id="pursue",Type=CommandType.Charge,SquadId="foot",TargetSquadId="guard"};
        var step=sim.Advance(new[]{order});
        Assert.That(step.Events.First().Type,Is.EqualTo("Accepted"));
        var control=new FieldBattleSimulation(rules,input);
        for(int i=0;i<3;i++)control.Advance(Array.Empty<BattleCommand>());
        sim.Advance(Array.Empty<BattleCommand>());
        Assert.That(sim.Squads[0].X,Is.GreaterThan(control.Squads[0].X));
        var restored=FieldBattleSimulation.Restore(rules,input,sim.Save());
        while(!sim.Complete)sim.Advance(Array.Empty<BattleCommand>());
        while(!restored.Complete)restored.Advance(Array.Empty<BattleCommand>());
        Assert.That(JsonConvert.SerializeObject(restored.Report()),Is.EqualTo(JsonConvert.SerializeObject(sim.Report())));
    }

    [TestCase(true)] [TestCase(false)]
    public void AssaultArchersPreferAnOpenShotButRespectAMarkedShield(bool marked)
    {
        rules.Units[(int)UnitType.Archer].Range=100;
        var input=Match(new[]{Unit("bow",UnitType.Archer)},
            new[]{Unit("shield",UnitType.Shield),Unit("open",UnitType.Spear,5)});
        input.Enemy.Stance=Stance.Steady;
        if(marked)input.Commands=new[]{new BattleCommand{Tick=1,Id="mark",Type=CommandType.Charge,
            SquadId="bow",TargetSquadId="shield"}};
        var sim=new FieldBattleSimulation(rules,input);
        for(int tick=0;tick<3;tick++)sim.Advance(Array.Empty<BattleCommand>());
        Assert.That(sim.Squads[0].TargetId,Is.EqualTo(marked?"shield":"open"));
        if(marked)Assert.That(sim.Opportunity(BattleSide.Player),Is.Null);
    }

    [Test]
    public void AWaitingReserveNeedsDeploymentBeforeChasingACommander()
    {
        var reserve=Unit("R",UnitType.Cavalry,0,0);reserve.Role=SquadRole.Reserve;
        var input=Match(new[]{Unit("line",UnitType.Shield),reserve},new[]{Unit("guard",UnitType.Spear)});
        input.Enemy.CommanderGuardId="guard";
        input.Commands=new[]{new BattleCommand{Id="retire",Tick=1,Type=CommandType.SetStance,
            Side=BattleSide.Enemy,Stance=Stance.Withdraw}};
        var sim=new FieldBattleSimulation(rules,input);
        sim.Advance(Array.Empty<BattleCommand>());
        var step=sim.Advance(new[]{
            new BattleCommand{Id="early",Tick=2,Type=CommandType.Charge,SquadId="R",TargetSquadId="guard"},
            new BattleCommand{Id="deploy",Tick=2,Type=CommandType.DeployReserve,SquadId="R"},
            new BattleCommand{Id="chase",Tick=2,Type=CommandType.Charge,SquadId="R",TargetSquadId="guard"},
            new BattleCommand{Id="repeat",Tick=2,Type=CommandType.Charge,SquadId="line",TargetSquadId="guard"}});
        Assert.That(step.Events.Take(4).Select(e=>e.Type),
            Is.EqualTo(new[]{"Rejected","Accepted","Accepted","Rejected"}));
    }
}
