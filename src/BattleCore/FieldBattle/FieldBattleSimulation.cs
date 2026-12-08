using System;
using System.Collections.Generic;
using System.Linq;

namespace WarringStates.BattleCore.FieldBattle
{
    public sealed partial class FieldBattleSimulation : IBattleSimulation
    {
        private readonly FieldRules rules;
        private readonly BattleRandom random;
        private readonly string battleId;
        private readonly uint seed;
        private readonly FieldArmy[] armies;
        private readonly FieldSquad[] squads;
        private readonly ILookup<int, BattleCommand> schedule;
        private readonly List<BattleCommand> liveCommands = new List<BattleCommand>();
        private readonly List<BattleEvent> highlights = new List<BattleEvent>();
        private readonly List<BattleEvent> events = new List<BattleEvent>();
        private readonly BattleSide? defender;
        private readonly int defenseTarget;
        private int decisionTick;
        private bool compressedPursuit;
        private readonly List<DirectorEvent> director = new List<DirectorEvent>();
        private readonly List<(decimal x,decimal y)[]> positions = new List<(decimal,decimal)[]>();
        private void Snapshot() => positions.Add(squads.Select(s=>(s.X,s.Y)).ToArray());
        private void Direct(DirectorKind kind, FieldSquad source, FieldSquad target, string line,bool cutIn=false,string order="",decimal impact=0)
        {
            string commander=Army(source.Side).Commander;
            var anchor=new ContactFrame(Tick,source.X,source.Y,target.X,target.Y);
            director.Add(new DirectorEvent(kind,commander,source.Id,target.Id,anchor,
                FormattableString.Invariant($"开战 {Tick} 秒，{commander}{line}！"),cutIn,order,impact));
        }
        private BattleOutcome? outcome;
        private string reason = "";
        public int Tick { get; private set; }
        public bool Complete { get; private set; }
        public uint RandomState => random.State;
        public IReadOnlyList<FieldSquad> Squads { get; }
        public decimal Authority(BattleSide side) => Army(side).Authority;
        public Stance CurrentStance(BattleSide side) => Army(side).Stance;
        public int StanceReadyAt(BattleSide side) => Army(side).NextStance;
        public int LocalReadyAt(BattleSide side) => Army(side).NextLocal;

        public FieldBattleSimulation(FieldRules rules, BattleInputSnapshot input)
        {
            rules.Validate();
            if (input.RulesVersion != rules.Version || string.IsNullOrWhiteSpace(input.BattleId))
                throw new ArgumentException("Invalid battle ID or incompatible balance version.");
            defender=input.Defender;
            defenseTarget=input.DefenseTargetTicks;
            if(defender.HasValue && (!Enum.IsDefined(typeof(BattleSide),defender.Value) || defenseTarget<1 || defenseTarget>rules.End.Timeout))
                throw new ArgumentException("Invalid defense objective.");
            commandBattle=input.CommandBattle;
            if(commandBattle){
                rules.Tactics.Validate(rules.Deployment);
                if(input.Player.Shape==ArmyFormation.None || input.Enemy.Shape==ArmyFormation.None)
                    throw new ArgumentException("Choose an initial formation.");
            }
            this.rules = rules;
            battleId = input.BattleId;
            seed = input.Seed;
            random = new BattleRandom(seed);
            armies = new[] { new FieldArmy(input.Player, BattleSide.Player, rules), new FieldArmy(input.Enemy, BattleSide.Enemy, rules) };
            squads = armies.SelectMany(a => a.Squads).ToArray();
            if (squads.Select(s => s.Id).Distinct(StringComparer.Ordinal).Count() != squads.Length)
                throw new ArgumentException("Squad IDs must be unique within battle.");
            if (input.Commands.Any(c => c.Tick < 1)) throw new ArgumentException("Command tick must be positive.");
            schedule = input.Commands.Select(CopyCommand).ToLookup(c => c.Tick);
            cover = input.Woodland.Select(p => p.Freeze(rules.Deployment)).ToArray();
            foreach (var s in squads) RefreshCover(s);
            Squads = Array.AsReadOnly(squads);
            Snapshot();
        }

        private static BattleCommand CopyCommand(BattleCommand c) => new BattleCommand
        {
            Id = c.Id, Tick = c.Tick, Side = c.Side, Type = c.Type, SquadId = c.SquadId,
            TargetSquadId = c.TargetSquadId, TargetOfficerId = c.TargetOfficerId, TargetZone = c.TargetZone, Stance = c.Stance
        };

        public BattleCheckpoint Save() => new BattleCheckpoint
        {
            BattleId = battleId, RulesVersion = rules.Version, Seed = seed, Tick = Tick,
            RandomState = random.State, LiveCommands = liveCommands.Select(CopyCommand).ToArray()
        };

        public static FieldBattleSimulation Restore(FieldRules rules, BattleInputSnapshot input, BattleCheckpoint save)
        {
            if (save.BattleId != input.BattleId || save.RulesVersion != rules.Version || save.Seed != input.Seed ||
                save.Tick < 0 || save.Tick > rules.End.Timeout + rules.End.PursuitLimit ||
                save.LiveCommands.Any(c => c.Tick < 1 || c.Tick > save.Tick))
                throw new ArgumentException("Incompatible battle checkpoint.");
            var sim = new FieldBattleSimulation(rules, input);
            var live = save.LiveCommands.ToLookup(c => c.Tick);
            while (sim.Tick < save.Tick && !sim.Complete) sim.Advance(live[sim.Tick + 1].ToArray());
            if (sim.Tick != save.Tick || sim.RandomState != save.RandomState)
                throw new ArgumentException("Battle checkpoint diverged from replay.");
            return sim;
        }

        public static BattleResultReport Delegate(FieldRules rules, BattleInputSnapshot input)
        {
            var sim = new FieldBattleSimulation(rules, input);
            while (!sim.Complete) sim.Advance(Array.Empty<BattleCommand>());
            return sim.Report();
        }

        public BattleTickResult Advance(IReadOnlyList<BattleCommand> commands)
        {
            if (Complete) throw new InvalidOperationException("Battle is complete.");
            int firstEvent=director.Count;
            Tick++;
            events.Clear();
            LastImpacts = Array.Empty<FieldImpact>();
            foreach (var c in schedule[Tick]) Dispatch(c);
            foreach (var c in commands)
            {
                if (c.Tick == Tick) liveCommands.Add(CopyCommand(c));
                Dispatch(c);
            }
            if (outcome.HasValue)
            {
                if (!Complete)
                {
                    var winner = Army(Winner());
                    var guard = ExposedCommander(winner.Side);
                    if (guard != null && winner.Controller.HasValue && Tick % rules.Ai.Interval == 0 &&
                        Tick >= winner.NextLocal && !winner.Squads.Any(s => s.PursuitTarget == guard))
                    {
                        var pursuer = winner.Squads.Where(s => s.Active && s != winner.Battery)
                            .OrderBy(s => Distance(s, guard) / rules.Units[(int)s.Unit].Speed).FirstOrDefault();
                        if (pursuer != null) Dispatch(new BattleCommand {
                            Id = FormattableString.Invariant($"npc/{winner.Side}/{Tick}/pursue"), Tick = Tick,
                            Side = winner.Side, Type = CommandType.Charge, SquadId = pursuer.Id, TargetSquadId = guard.Id });
                    }
                    Pursue();
                }
            }
            else
            {
                if (Tick % rules.Ai.Interval == 0)
                    foreach (var army in armies) Decide(army);
                TraceState("接令后");
                MoveFormations();
                TraceState("移动与增援后");
                ResolveCombat();
                ApplyPanic();
                DetermineOutcome();
            }
            Snapshot();
            UpdateOpenings();
            TraceState("结算后");
            return new BattleTickResult { Tick = Tick, Outcome = outcome, IsComplete = Complete, DirectorEvents=director.Skip(firstEvent).ToArray(), Events = events.Select(CopyEvent).ToArray() };
        }

        private FieldArmy Army(BattleSide side) => armies[(int)side];
        private FieldArmy Enemy(BattleSide side) => armies[1 - (int)side];
        private static decimal Stat(decimal value) => Math.Max(0, Math.Min(100, value));
        private decimal Home(FieldSquad s) => s.Side == BattleSide.Player ? 0 : rules.Deployment.Depth;
        private decimal Width => rules.Deployment.Cell * rules.Deployment.Columns;
        private static decimal Distance(FieldSquad a, FieldSquad b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);
        private static bool Front(FieldSquad defender, FieldSquad attacker)
        {
            decimal x=(attacker.X-defender.X)*defender.Direction, y=(attacker.Y-defender.Y)*defender.Direction;
            int octant=defender.FacingOctant;
            int fx=octant>=1 && octant<=3?1:octant>=5?-1:0;
            int fy=octant==0 || octant==1 || octant==7?1:octant>=3 && octant<=5?-1:0;
            decimal forward=x*fx+y*fy;
            return forward>0 && forward>=Math.Abs(x*fy-y*fx);
        }
        private static BattleEvent CopyEvent(BattleEvent e) => new BattleEvent
        {
            Id = e.Id, Tick = e.Tick, Type = e.Type, SourceSquadId = e.SourceSquadId, TargetSquadId = e.TargetSquadId,
            Reason = e.Reason, MoraleDelta = e.MoraleDelta, FormationDelta = e.FormationDelta,
            ContributingCommandIds = e.ContributingCommandIds.ToArray()
        };

        private BattleEvent Log(string type, FieldSquad? source, FieldSquad? target, string why, params string[] ids)
        {
            var e = new BattleEvent { Id = FormattableString.Invariant($"{Tick}/{events.Count}"), Tick = Tick,
                Type = type, SourceSquadId = source?.Id, TargetSquadId = target?.Id, Reason = why,
                ContributingCommandIds = ids.Where(id => id.Length > 0).ToArray() };
            events.Add(e);
            return e;
        }

        private bool TacticalBattle => commandBattle && rules.Opportunities != null;

        private void QueuePanic(FieldSquad source)
        {
            if (!TacticalBattle || source.Reserve || source.Flight != FlightFate.None) return;
            // FieldArmy stores squads in ordinal ID order. A recipient takes one shock next tick.
            foreach (var ally in Army(source.Side).Squads)
                if (ally.Active && ally.PanicSource == null && Tick + 1 >= ally.NextPanic &&
                    Distance(ally, source) <= rules.Deployment.SupportRadius)
                    ally.PanicSource = source;
        }

        private void ApplyPanic()
        {
            if (!TacticalBattle) return;
            foreach (var ally in squads)
            {
                var source = ally.PanicSource;
                ally.PanicSource = null;
                if (source == null || !ally.Active) continue;
                decimal lost = Math.Min(ally.Morale, rules.Opportunities!.PanicMorale);
                ally.Morale -= lost;
                ally.NextPanic = Tick + rules.Opportunities.PanicCooldown;
                Direct(DirectorKind.DominoRout,source,ally,"阵中惊呼四起，邻阵随之动摇");
                Log("Panic", source, ally, "附近友军溃败").MoraleDelta = -lost;
            }
        }

        private void DetermineOutcome()
        {
            foreach (var army in armies)
            {
                foreach (var s in army.Squads.Where(s => !s.Routed && (s.Soldiers == 0 || s.Morale < rules.Combat.RoutBelow)))
                {
                    s.Routed = true;
                    QueuePanic(s);
                    var enemy = Enemy(s.Side);
                    enemy.Authority = Math.Min(rules.Command.AuthorityMax, enemy.Authority + rules.Command.RoutGain);
                    Log("Rout", s, null, s.Soldiers==0 ? "兵力耗尽" : "士气低于溃败线");
                }
                army.CollapseTicks = army.Organized <= army.Initial * rules.End.CollapseFraction ? army.CollapseTicks + 1 : 0;
            }
            bool Overrun(FieldArmy a) => TacticalBattle && (a.Organized==0 ||
                (a.CommanderGuard?.Routed==true || a.CollapseTicks>0) && Enemy(a.Side).Organized>=rules.Opportunities!.OverrunRatio*a.Organized);
            bool Lost(FieldArmy a) => Overrun(a) || a.Stance==Stance.Withdraw || a.CollapseTicks >= rules.End.CollapseHold || a.Squads.All(s => s.Flight == FlightFate.Escaped || s.Soldiers == 0);
            bool left = Lost(armies[0]), right = Lost(armies[1]);
            bool held=!left && !right && defender.HasValue && Tick>=defenseTarget;
            if (!left && !right && !held && Tick < rules.End.Timeout) return;
            outcome = held ? (defender==BattleSide.Player ? BattleOutcome.PlayerVictory : BattleOutcome.EnemyVictory) : left == right ? BattleOutcome.Draw : left ? BattleOutcome.EnemyVictory : BattleOutcome.PlayerVictory;
            compressedPursuit=outcome!=BattleOutcome.Draw && Overrun(Enemy(Winner()));
            decisionTick = Tick;
            reason = held ? "守方坚持至目标时刻" : left && right ? "双方同时失格" : !left && !right ? "野战到时" : armies.Any(a=>a.Stance==Stance.Withdraw) ? "全军撤退" : "组织兵力崩溃或全军离场";
            Complete = outcome == BattleOutcome.Draw || rules.End.PursuitLimit == 0 || !Fugitives().Any();
            if (InPursuit && TacticalBattle && ExposedCommander(Winner()) is FieldSquad guard)
            {
                var lead=Pursuers().OrderBy(s=>Distance(s,guard)/rules.Units[(int)s.Unit].Speed).FirstOrDefault();
                if(lead!=null){
                    if(compressedPursuit){lead.PursuitTarget=guard;lead.PursuitFrom=Tick+1;}
                    Direct(DirectorKind.Encirclement,lead,guard,"挥旗合围，直追敌帅");
                }
            }
            if (Complete && outcome != BattleOutcome.Draw) FinishFlight();
        }

        private static (decimal x, decimal y) Towards(FieldSquad s, decimal x, decimal y, decimal speed)
        {
            var dx = x - s.X;
            var dy = y - s.Y;
            var distance = Math.Abs(dx) + Math.Abs(dy);
            if (distance <= speed || distance == 0) return (x, y);
            return (s.X + dx / distance * speed, s.Y + dy / distance * speed);
        }
    }
}
