using System;
using System.Linq;

namespace WarringStates.BattleCore.FieldBattle
{
    public sealed partial class FieldBattleSimulation
    {
        private void Dispatch(BattleCommand c)
        {
            var error = Apply(c);
            Trace?.Invoke(new {Tick,kind="order",command=CopyCommand(c),accepted=error==null,error});
            Log(error == null ? "Accepted" : "Rejected", squads.FirstOrDefault(s=>s.Id==c.SquadId),
                squads.FirstOrDefault(s=>s.Id==c.TargetSquadId), error ?? c.Type.ToString(), c.Id);
        }

        private string? Apply(BattleCommand c)
        {
            if (c.Tick != Tick || !Enum.IsDefined(typeof(BattleSide), c.Side) ||
                !Enum.IsDefined(typeof(CommandType), c.Type) || string.IsNullOrWhiteSpace(c.Id)) return "指令无效";
            if (c.TargetOfficerId != null || (c.Stance.HasValue && c.Type != CommandType.SetStance) ||
                (c.TargetZone.HasValue && c.Type != CommandType.Charge) ||
                (c.TargetSquadId != null && c.Type != CommandType.Charge && c.Type != CommandType.ExploitOpening && c.Type != CommandType.Feint) ||
                (c.SquadId != null && (c.Type == CommandType.Feint || c.Type == CommandType.SetStance || c.Type == CommandType.EndPursuit)))
                return "目标无效";
            var a = Army(c.Side);
            var p = rules.Command;
            if (outcome.HasValue)
            {
                if (TacticalBattle && InPursuit && c.Side == Winner() && c.Type == CommandType.DeployReserve)
                    return DeployReserve(a, c.SquadId);
                if (TacticalBattle && c.Type == CommandType.Charge) return OrderPursuit(c);
                if (c.Type != CommandType.EndPursuit || c.Side != Winner() || Complete) return "战局已定";
                FinishFlight();
                Complete = true;
                return null;
            }
            if (a.Stance == Stance.Withdraw) return "已全军撤退";
            if (c.Type == CommandType.SetStance)
            {
                if (!c.Stance.HasValue || !Enum.IsDefined(typeof(Stance), c.Stance.Value) || c.Stance == a.Stance) return "心态无效";
                if (c.Stance != Stance.Withdraw && Tick < a.NextStance) return "心态冷却";
                a.Stance = c.Stance.Value;
                a.NextStance = Tick + p.StanceCooldown;
                return null;
            }
            var s = a.Squads.FirstOrDefault(u => u.Id == c.SquadId);
            var target = Enemy(a.Side).Squads.FirstOrDefault(u => u.Id == c.TargetSquadId && u.Active && !u.Concealed);
            if (c.TargetSquadId != null && target == null) return "目标无效";
            if (c.TargetZone.HasValue && !Enum.IsDefined(typeof(BattleZone), c.TargetZone.Value)) return "战区无效";
            if (c.Type == CommandType.ExploitOpening)
            {
                var cue=Opportunity(c.Side);
                if(cue==null || cue.Actor!=s || cue.Target!=target || s==null || target==null || !s.Active ||
                    !target.Active || target.Concealed || s.Concealed || Tick<a.NextLocal) return "战机已失";
                var rule=rules.Highlights[(int)s.Unit];
                if(Tick<s.NextHighlight || s.Energy<Math.Max(rule.Cost,rule.MinEnergy) || s.Formation<rule.MinFormation)return "编队尚未就绪";
                CommitHighlight(new Hit {Source=s,Target=target,Cause="乘隙出击",Morale=rule.Morale,Formation=rule.Formation},c.Id);
                a.NextLocal=Tick+rules.Command.LocalCooldown;
                return null;
            }
            if (c.Type == CommandType.DeployReserve) return DeployReserve(a, c.SquadId);
            if (c.Type == CommandType.EnterWoodland)
            {
                if (s == null || !s.Active || s.Unit != UnitType.Cavalry || cover.Length == 0) return "无可用伏骑或林地";
                if (Tick < a.NextLocal) return "局部令冷却";
                s.CoverObjective = cover.OrderBy(patch => Math.Abs(s.X-(patch.Left+patch.Right)/2) +
                    Math.Abs(s.Y-(patch.Near+patch.Far)/2)).First();
                s.Local = null;
                a.NextLocal = Tick + p.LocalCooldown;
                return null;
            }
            if (c.Type == CommandType.Hold || c.Type == CommandType.Charge || c.Type == CommandType.FallBack)
            {
                if (s == null || !s.Active) return "编队不可用";
                if (c.TargetOfficerId != null || ((target != null || c.TargetZone.HasValue) && c.Type != CommandType.Charge) ||
                    (c.Type == CommandType.Charge && (target != null) == c.TargetZone.HasValue)) return "目标无效";
                if (Tick < a.NextLocal) return "局部令冷却";
                s.CoverObjective = null;
                s.Local = c.Type;
                s.LocalCommandId = c.Id;
                s.LocalFrom = Tick + 1;
                s.LocalUntil = s.LocalFrom + p.LocalDuration;
                s.OrderedTarget = target?.Id;
                s.OrderedZone = c.TargetZone;
                a.NextLocal = Tick + p.LocalCooldown;
                return null;
            }
            if (c.Type != CommandType.Rally && c.Type != CommandType.Breakthrough && c.Type != CommandType.Feint) return "阶段无效";
            if (c.Type == CommandType.Feint ? target == null : s == null || !s.Active) return "军令目标无效";
            int order = (int)c.Type - (int)CommandType.Rally;
            if (Tick < a.NextOrder || Tick < a.OrderReady[order]) return "军令冷却";
            if (a.Authority < p.OrderCosts[order]) return "军威不足";
            a.Authority -= p.OrderCosts[order];
            a.NextOrder = Tick + p.OrderSharedCooldown;
            a.OrderReady[order] = Tick + p.OrderCooldowns[order];
            if (c.Type == CommandType.Feint)
            {
                target!.Morale = Stat(target.Morale - p.FeintMorale);
                target.Formation = Stat(target.Formation - p.FeintFormation);
            }
            else if (c.Type == CommandType.Rally) s!.Morale = Stat(s.Morale + p.RallyMorale);
            else
            {
                s!.BuffCommandId = c.Id;
                s.BuffUntil = Tick + p.BreakthroughDuration;
            }
            return null;
        }

        private string? DeployReserve(FieldArmy army, string? id)
        {
            var reserve = army.Squads.FirstOrDefault(s => s.Id == id);
            if (reserve == null || !reserve.Reserve || reserve.Routed || reserve.Soldiers == 0 ||
                reserve.Flight != FlightFate.None) return "无待命预备队";
            reserve.Reserve = false;
            reserve.AwaitingArrival = !InPursuit;
            return null;
        }

        // The controller reads formations and emits the same dated commands as the host.
        // Its stance is the current strategic state; tactical overrides expire normally.
        private void Decide(FieldArmy a)
        {
            if (!a.Controller.HasValue || a.Stance == Stance.Withdraw) return;
            var ours = a.Squads.Where(s => s.Active).ToArray();
            var foes = Enemy(a.Side).Squads.Where(s => s.Active && !s.Concealed).ToArray();
            if (ours.Length == 0)
            {
                var waiting = a.Squads.FirstOrDefault(s => s.Reserve && !s.Routed);
                if (waiting != null) Send(CommandType.DeployReserve, waiting);
                return;
            }
            if (foes.Length == 0) return;
            var weak = ours.OrderBy(s => s.Morale).First();
            var front = ours.OrderByDescending(s => Math.Abs(s.Y - Home(s))).First();
            var foe = foes.OrderBy(s => Distance(front, s)).First();
            bool pressured = ours.Sum(s => (long)s.Soldiers) < foes.Sum(s => (long)s.Soldiers) * rules.Ai.PressureRatio;
            bool extended = Math.Abs(foe.Y - Home(foe)) > rules.Deployment.Depth * rules.Ai.OverextendedFraction;
            bool spent = a.Organized <= a.Initial * rules.Ai.ReserveRatio;
            var cavalry = ours.FirstOrDefault(s => s.Unit == UnitType.Cavalry);
            var spear = ours.FirstOrDefault(s => s.Unit == UnitType.Spear);
            bool wingThreat = foes.Any(f => f.Unit == UnitType.Cavalry && Lane(f.X) != (int)BattleZone.Center &&
                ours.Any(s => Distance(s, f) <= rules.Deployment.SupportRadius));
            bool underArrows = foes.Any(f => f.Unit == UnitType.Archer && ours.Any(s => InRange(f, s) && !Melee(f, s)));
            var reserve = a.Squads.FirstOrDefault(s => s.Reserve && !s.Routed);
            void Send(CommandType type, FieldSquad? actor = null, FieldSquad? target = null, Stance? stance = null)
            {
                Dispatch(new BattleCommand { Id = FormattableString.Invariant($"npc/{a.Side}/{Tick}/{type}"),
                    Tick = Tick, Side = a.Side, Type = type, SquadId = actor?.Id, TargetSquadId = target?.Id, Stance = stance });
            }
            Stance desired;
            switch (a.Controller.Value)
            {
                case AiTemplate.CentralBreakthrough: desired = spent && pressured ? Stance.Steady : Stance.Assault; break;
                case AiTemplate.FlankEnvelopment: desired = cavalry == null ? Stance.Assault : Stance.Flank; break;
                case AiTemplate.SteadyAttrition: desired = underArrows && pressured ? Stance.Assault : Stance.Steady; break;
                case AiTemplate.BaitAndCounter: desired = extended || spent ? Stance.Assault : Stance.Steady; break;
                default: desired = spent || extended ? Stance.Assault : Stance.Steady; break;
            }
            if (a.Stance != desired && Tick >= a.NextStance) Send(CommandType.SetStance, stance: desired);
            bool reinforce = a.Controller switch
            {
                AiTemplate.CentralBreakthrough => wingThreat || spent,
                AiTemplate.FlankEnvelopment => spent || extended,
                AiTemplate.SteadyAttrition => underArrows || spent,
                AiTemplate.BaitAndCounter => extended,
                _ => pressured || spent || foe.Energy < rules.Combat.TiredEnergy
            };
            if (reserve != null && (reinforce || (TacticalBattle && weak.Morale < rules.Ai.RallyBelow)))
                Send(CommandType.DeployReserve, reserve);
            if (Tick >= a.NextLocal)
            {
                var threat = Opportunity(Enemy(a.Side).Side);
                var opening = Opportunity(a.Side);
                if (threat != null && threat.Actor.Unit == UnitType.Cavalry && threat.Target.Unit == UnitType.Spear &&
                    !threat.Target.Holding && Front(threat.Target, threat.Actor))
                    Send(CommandType.Hold, threat.Target);
                else if (threat != null && threat.Actor.Unit == UnitType.Archer &&
                    threat.Target.Morale < rules.Ai.RallyBelow && !threat.Target.FallingBack)
                    Send(CommandType.FallBack, threat.Target);
                else if (opening != null && opening.Actor.Unit == UnitType.Shield && opening.Actor.Holding && desired == Stance.Assault)
                    Send(CommandType.Charge, opening.Actor, opening.Target);
                else if (spear != null && foes.Any(f => f.Unit == UnitType.Cavalry && Front(spear, f) && Distance(spear, f) <= rules.Deployment.SupportRadius))
                    Send(CommandType.Hold, spear);
                else if (desired == Stance.Flank && cavalry != null)
                    Send(CommandType.Charge, cavalry, foes.OrderBy(f => f.Unit == UnitType.Spear).ThenBy(f => Distance(cavalry, f)).First());
                else if (desired == Stance.Assault) Send(CommandType.Charge, front, foe);
                else if (weak.Morale < rules.Ai.RallyBelow) Send(CommandType.FallBack, weak);
            }
            if (Tick < a.NextOrder) return;
            if (weak.Morale < rules.Ai.RallyBelow) Send(CommandType.Rally, weak);
            else if (desired == Stance.Assault) Send(CommandType.Breakthrough, front);
            else Send(CommandType.Feint, target: foe);
        }
    }
}
