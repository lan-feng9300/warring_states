using System;
using System.Collections.Generic;
using System.Linq;

namespace WarringStates.BattleCore.FieldBattle
{
    public sealed partial class FieldBattleSimulation
    {
        private int PursuitLimit => TacticalBattle ? Math.Min(rules.Opportunities!.ChaseTicks,rules.End.PursuitLimit) : rules.End.PursuitLimit;
        public int PursuitRemaining => InPursuit ? PursuitLimit-(Tick-decisionTick) : 0;
        private HighlightClip MakeClip(DirectorEvent e)
        {
            int a=Array.FindIndex(squads,s=>s.Id==e.SourceId), b=Array.FindIndex(squads,s=>s.Id==e.TargetId);
            int start=Math.Max(0,e.Anchor.Tick-2), end=Math.Min(Tick,e.Anchor.Tick+2);
            return new HighlightClip(e,Enumerable.Range(start,end-start+1)
                .Select(t=>new ContactFrame(t,positions[t][a].x,positions[t][a].y,positions[t][b].x,positions[t][b].y)).ToArray());
        }
        private BattleSide Winner() => outcome == BattleOutcome.PlayerVictory ? BattleSide.Player : BattleSide.Enemy;
        private IEnumerable<FieldSquad> Fugitives() => Enemy(Winner()).Squads.Where(s => s.Soldiers > 0 && s.Flight == FlightFate.None);
        private int Lane(decimal x) => Math.Min(2, (int)(x * 3 / Width));
        private decimal GateX(int lane) => (lane + 0.5m) * Width / 3;
        private bool[] Gates(FieldSquad[] pursuers, decimal exitY)
        {
            return Enumerable.Range(0, 3).Select(i => pursuers.Any(s =>
                Math.Abs(s.X - GateX(i)) + Math.Abs(s.Y - exitY) <= rules.End.ExitRadius)).ToArray();
        }

        public bool InPursuit => outcome.HasValue && outcome != BattleOutcome.Draw && !Complete;

        public FieldSquad? ExposedCommander(BattleSide side)
        {
            if (!TacticalBattle || !InPursuit || side != Winner()) return null;
            var guard = Enemy(side).CommanderGuard;
            return guard != null && guard.Soldiers > 0 && guard.Flight == FlightFate.None &&
                !guard.Concealed && !guard.Reserve ? guard : null;
        }

        private string? OrderPursuit(BattleCommand c)
        {
            var guard = ExposedCommander(c.Side);
            if (guard == null || c.TargetSquadId != guard.Id || c.TargetZone.HasValue) return "无可追捕的帅旗";
            var a = Army(c.Side);
            var actor = a.Squads.FirstOrDefault(s => s.Id == c.SquadId);
            if (actor == null || !actor.Active || actor == a.Battery) return "编队不可用";
            if (Tick < a.NextLocal) return "局部令冷却";
            actor.PursuitTarget = guard;
            actor.PursuitFrom = Tick + 1;
            a.NextLocal = Tick + rules.Command.LocalCooldown;
            return null;
        }

        private FieldSquad[] Pursuers()
        {
            var army = Army(Winner());
            return army.Squads.Where(s => s.Active && (!TacticalBattle || s != army.Battery)).ToArray();
        }

        private void Pursue()
        {
            var losers = Fugitives().ToArray();
            var winners = Pursuers();
            if (losers.Length == 0) { Complete = true; return; }
            var exitY = Home(losers[0]);
            // Foot formations cover their channel. Cavalry close on the nearest fleeing formation.
            var pace=TacticalBattle && compressedPursuit ? rules.Opportunities!.PursuitSpeed : 1m;
            var next = winners.Select(s =>
            {
                var marked = s.PursuitTarget;
                if (marked != null && Tick >= s.PursuitFrom && marked.Flight == FlightFate.None && marked.Soldiers > 0)
                    return Towards(s, marked.X, marked.Y, pace*rules.Units[(int)s.Unit].Speed);
                var target = losers.OrderBy(f => Distance(s, f)).First();
                var speed = pace*rules.Units[(int)s.Unit].Speed;
                return s.Unit == UnitType.Cavalry ? Towards(s, target.X, target.Y, speed) :
                    Towards(s, GateX(Lane(s.X)), exitY, speed);
            }).ToArray();
            for (int i = 0; i < winners.Length; i++) (winners[i].X, winners[i].Y) = next[i];
            var gates = Gates(winners, exitY);
            foreach (var f in losers)
            {
                var gate = Enumerable.Range(0, 3).OrderBy(i => gates[i]).ThenBy(i => Math.Abs(f.X - GateX(i))).First();
                var pos = Towards(f, GateX(gate), exitY, rules.End.EscapeSpeed);
                (f.X, f.Y) = pos;
                if (TacticalBattle && f.Concealed && TerrainAt(f) == null) f.Concealed = false;
                if (!gates[gate] && f.Y == exitY && f.X == GateX(gate))
                {
                    f.Flight = FlightFate.Escaped;
                    Log("Escape",f,null,"从未封锁出口脱离追捕");
                    continue;
                }
                bool contact = winners.Any(s => Distance(s, f) <= rules.End.ContactRadius);
                f.Controlled = gates.All(g => g) && contact ? f.Controlled + 1 : 0;
                if (f.Controlled >= rules.End.ControlHold)
                {
                    CaptureFugitive(f,winners);
                    Log("Enclosed", null, f, "三路封锁并连续接触");
                }
            }
            if (Tick - decisionTick >= PursuitLimit) FinishFlight();
            Complete = !Fugitives().Any();
        }

        private void CaptureFugitive(FieldSquad f,FieldSquad[] winners)
        {
            f.Flight=FlightFate.Captured;
            if(f!=Army(f.Side).CommanderGuard)return;
            var captor=winners.OrderBy(s=>Distance(s,f)).First();
            Direct(DirectorKind.CommanderCapture,captor,f,"合围截下"+Army(f.Side).Commander+"的帅旗");
        }

        private void FinishFlight()
        {
            var winners = Pursuers();
            foreach (var f in Fugitives())
            {
                bool contact = winners.Any(s => Distance(s, f) <= rules.End.ContactRadius);
                bool enclosed = Gates(winners, Home(f)).All(g => g);
                if (contact && random.NextFraction() < rules.End.ContactCapture){
                    CaptureFugitive(f,winners);
                    Log("Capture",null,f,"追捕结束时近距控制");
                }
                else
                {
                    // Only unresolved, trapped survivors enter the terminal death pool.
                    if (contact && enclosed) f.TrappedDead = (int)decimal.Floor(f.Soldiers * rules.End.TrappedDeath);
                    f.Flight = FlightFate.Escaped;
                    Log("Escape",f,null,"追捕结束未被控制");
                }
            }
        }

        public BattleResultReport Report()
        {
            if (!Complete || !outcome.HasValue) throw new InvalidOperationException("Battle is in progress.");
            return new BattleResultReport { BattleId = battleId, RulesVersion = rules.Version, Seed = seed,
                FinalRandomState = random.State, Outcome = outcome.Value, Reason = reason,
                DecisionTick = decisionTick, ElapsedTicks = Tick, Armies = armies.Select(ReportArmy).ToArray(),
                Clips=director.Select(MakeClip).ToArray(),
                Timeline = highlights.OrderBy(e => e.MoraleDelta + e.FormationDelta).Take(3).OrderBy(e => e.Tick).Select(CopyEvent).ToArray() };
        }

        private ArmyReport ReportArmy(FieldArmy a)
        {
            bool draw = outcome == BattleOutcome.Draw;
            bool won = !draw && a.Side == Winner();
            var p = rules.Rating;
            var organized = a.Organized / (decimal)a.Initial;
            decimal rating = p.Base + p.OrganizedWeight * organized + p.ImpactWeight * Math.Min(1, a.Impact / p.ImpactScale) +
                p.OutcomeWeight * (draw ? 0 : won ? 1 : -1);
            return new ArmyReport { Side = a.Side, CommanderId = a.Commander, OrganizedFraction = organized,
                CommanderGuardId=a.CommanderGuard?.Id,
                CommanderFlight=a.CommanderGuard!=null && a.CommanderGuard.Soldiers>0 ? a.CommanderGuard.Flight : (FlightFate?)null,
                HighlightImpact = a.Impact, CommanderRating = decimal.Round(Math.Max(0, Math.Min(10, rating)), 2),
                HighlightCounts = (int[])a.Counts.Clone(), Squads = a.Squads.Select(s => Ledger(s, won)).ToArray() };
        }

        private SquadLedger Ledger(FieldSquad s, bool won)
        {
            var ratios = won || s.Flight == FlightFate.Escaped ? rules.Losses.Victory :
                s.Controlled >= rules.End.ControlHold ? rules.Losses.EnclosedDefeat : rules.Losses.Other;
            var losses = Distribute(s.Initial - s.Soldiers, ratios);
            var wounds = Distribute(losses[1], new[] { rules.Losses.LightWoundFraction, 1 - rules.Losses.LightWoundFraction });
            bool fled = s.Flight == FlightFate.Escaped || (s.Routed && s.Flight == FlightFate.None);
            return new SquadLedger { Id = s.Id, Initial = s.Initial, Flight = s.Flight, Dead = losses[0] + s.TrappedDead,
                LightWounded = wounds[0], HeavyWounded = wounds[1], Captured = losses[3] + (s.Flight == FlightFate.Captured ? s.Soldiers : 0),
                Escaped = losses[2] + (fled ? s.Soldiers - s.TrappedDead : 0),
                Returned = s.Flight == FlightFate.None && !s.Routed ? s.Soldiers : 0 };
        }

        // Largest remainder; pool index is the stable tie break.
        private static int[] Distribute(int count, decimal[] fractions)
        {
            var exact = fractions.Select(f => count * f).ToArray();
            var pools = exact.Select(x => (int)decimal.Floor(x)).ToArray();
            foreach (var index in Enumerable.Range(0, pools.Length).OrderByDescending(i => exact[i] - pools[i]).Take(count - pools.Sum()))
                pools[index]++;
            return pools;
        }
    }
}
