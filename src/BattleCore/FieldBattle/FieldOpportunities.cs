using System;
using System.Linq;

namespace WarringStates.BattleCore.FieldBattle
{
    public sealed class TacticalOpportunity
    {
        public FieldSquad Actor { get; }
        public FieldSquad Target { get; }
        public string Action { get; }
        public int Remaining { get; internal set; }
        public OpeningKind Kind { get; internal set; }
        public CommandType Recommended => CommandType.ExploitOpening;
        public string TargetId => Target.Id;
        public decimal FocusX => Target.X;
        public decimal FocusY => Target.Y;
        public int OpenedAt { get; internal set; }

        internal TacticalOpportunity(FieldSquad actor, FieldSquad target, string action, int remaining)
        {
            Actor = actor;
            Target = target;
            Action = action;
            Remaining = remaining;
        }
    }

    public sealed partial class FieldBattleSimulation
    {
        // Based only on visible positions and preparations. Reading a cue never consumes a roll.
        private readonly TacticalOpportunity?[] openings=new TacticalOpportunity?[2];
        private readonly int[] expires=new int[2];
        public TacticalOpportunity? Opportunity(BattleSide side) => openings[(int)side] is TacticalOpportunity cue && cue.Remaining>0 ? cue : null;
        private void UpdateOpenings()
        {
            foreach(var army in armies)
            {
                int i=(int)army.Side;
                var candidate=FindOpening(army.Side);
                var old=openings[i];
                if(candidate==null && old!=null && army.Stance!=Stance.Withdraw && !outcome.HasValue && !old.Actor.Concealed && old.Actor.Active && old.Target.Active && !old.Target.Concealed &&
                    Tick<expires[i]) candidate=old;
                if(candidate!=null && (candidate.Actor.NextHighlight>Tick+1 || army.NextLocal>Tick+1 ||
                    candidate.Actor.Energy<Math.Max(rules.Highlights[(int)candidate.Actor.Unit].MinEnergy,rules.Highlights[(int)candidate.Actor.Unit].Cost) ||
                    candidate.Actor.Formation<rules.Highlights[(int)candidate.Actor.Unit].MinFormation))candidate=null;
                if(candidate!=null)
                {
                    bool fresh=old==null || old.Actor!=candidate.Actor || old.Target!=candidate.Target || old.Kind!=candidate.Kind;
                    if(fresh) expires[i]=Tick+rules.Opportunities!.WindowTicks;
                    candidate.OpenedAt=fresh?Tick:old!.OpenedAt;
                    candidate.Remaining=expires[i]-Tick;
                }
                openings[i]=candidate;
            }
        }
        private TacticalOpportunity? FindOpening(BattleSide side)
        {
            if (!TacticalBattle || outcome.HasValue || Army(side).Stance == Stance.Withdraw) return null;
            TacticalOpportunity? best = null;
            foreach (var s in Army(side).Squads)
            {
                var f = s.Target;
                if (!s.Active || s.Concealed || s.FallingBack || s.AwaitingArrival || s == Army(side).Battery ||
                    f == null || !f.Active || f.Concealed) continue;
                var rule = rules.Highlights[(int)s.Unit];
                int horizon = rules.Opportunities!.ApproachTicks;
                if (s.Formation < rule.MinFormation || s.Energy < Math.Max(rule.MinEnergy, rule.Cost) ||
                    s.NextHighlight > Tick + horizon) continue;
                int remaining;
                string action;
                switch (s.Unit)
                {
                    case UnitType.Spear:
                        if (f.Unit != UnitType.Cavalry || f.Target != s || !f.Moving || f.RunUp == 0 ||
                            !Front(s, f) || Reach(s, f) > rules.Deployment.MeleeRange + ApproachReach(f, horizon)) continue;
                        action = s.Bracing ? "守住枪阵迎骑" : "骑队逼近，枪兵可坚守";
                        remaining = Math.Max(1, rule.Prepare - (s.Bracing ? s.Prepared : 0));
                        break;
                    case UnitType.Shield:
                        if (!Front(s, f) || !WeakFront(f) || PressuredFlank(s) ||
                            Reach(s, f) > rules.Units[(int)s.Unit].Range + ApproachReach(s, horizon)) continue;
                        action = "敌阵疲弱，盾兵可压阵";
                        remaining = Math.Max(1, rule.Prepare - (s.PreparedTarget == f ? s.Prepared : 0));
                        break;
                    case UnitType.Archer:
                        if (!InRange(s, f) || Melee(s, f) || Covered(s, f) || s.Moved) continue;
                        action = "已锁定，静止可自行齐射";
                        remaining = Math.Max(1, rule.Prepare - (s.PreparedTarget == f ? s.Prepared : 0));
                        break;
                    default:
                        bool turningFlank = s.Flanking && s.OnFlankLane && s.Moving;
                        if (!PinnedOrDisordered(s, f) || (Front(f, s) && !turningFlank) || Braced(f, s) ||
                            Reach(s, f) > rules.Deployment.MeleeRange + ApproachReach(s, horizon)) continue;
                        action = turningFlank ? "骑队绕侧，准备接敌" : "敌侧暴露，骑兵可破阵";
                        remaining = Math.Max(1, rule.Prepare - s.RunUp);
                        break;
                }
                remaining = Math.Max(remaining, s.NextHighlight - Tick);
                if (best == null || remaining < best.Remaining)
                    best = new TacticalOpportunity(s, f, action, remaining) { Kind=s.Unit==UnitType.Spear?OpeningKind.IncomingCharge:
                        s.Unit==UnitType.Shield?OpeningKind.WeakFront:s.Unit==UnitType.Archer?OpeningKind.ClearShot:OpeningKind.OpenFlank };
            }

            var enemy=Enemy(side);
            foreach(var target in enemy.Squads.Where(s=>s.Active && !s.Concealed))
            {
                bool isolated=target==enemy.CommanderGuard && !enemy.Squads.Any(s=>s!=target && s.Active && Distance(s,target)<=rules.Deployment.SupportRadius);
                foreach(var actor in Army(side).Squads.Where(s=>s.Active && !s.Concealed && !s.AwaitingArrival && s!=Army(side).Battery && s.Unit!=UnitType.Spear)
                    .OrderBy(s=>Distance(s,target)))
                {
                    var cost=rules.Highlights[(int)actor.Unit];
                    if(actor.NextHighlight>Tick+1 || actor.FallingBack || actor.Formation<cost.MinFormation ||
                        actor.Energy<Math.Max(cost.Cost,cost.MinEnergy))continue;
                    if(Reach(actor,target)>rules.Units[(int)actor.Unit].Range+ApproachReach(actor,rules.Opportunities!.ApproachTicks))continue;
                    bool exposed=target.Unit==UnitType.Archer && !Covered(actor,target);
                    if(!isolated && !exposed && (actor.Unit!=UnitType.Cavalry || Front(target,actor)))continue;
                    return new TacticalOpportunity(actor,target,isolated?"敌帅脱节，截住帅旗":exposed?"弓阵暴露，直取后列":"侧翼空虚，点击破阵",1)
                        {Kind=isolated?OpeningKind.IsolatedCommander:exposed?OpeningKind.ExposedArchers:OpeningKind.OpenFlank};
                }
            }
            return best;
        }

        public bool IsExecuting(FieldSquad actor, string commandId) =>
            actor.LocalCommandId == commandId && actor.Local.HasValue && Tick >= actor.LocalFrom && Tick < actor.LocalUntil;

        public string DescribeAction(FieldSquad actor, Func<string, string>? formationName = null)
        {
            string Name(string? id) => id == null ? "" : formationName?.Invoke(id) ?? id;
            if (actor.PursuitTarget != null && InPursuit) return "追赶帅旗";
            if (actor.Local.HasValue && Tick < actor.LocalUntil)
            {
                string order = actor.Local == CommandType.Charge ? "突击 " + Name(actor.OrderedTarget) :
                    actor.Local == CommandType.Hold ? "就地坚守" : "回撤";
                return Tick < actor.LocalFrom ? "准备" + order : order;
            }
            if (actor.CoverObjective != null) return "向林地机动";
            if (actor.AwaitingArrival) return "增援途中";
            if (actor.Bracing) return "架枪迎敌";
            if (actor.Moving) return "机动中";
            return actor.Target != null && !actor.Target.Concealed ? "对敌 " + Name(actor.Target.Id) : "待敌";
        }

        public string DescribeContact(FieldSquad actor, FieldSquad target)
        {
            if (!target.Active || target.Concealed || actor.Side == target.Side) return "目标不可见";
            decimal distance = Reach(actor, target);
            decimal range = rules.Units[(int)actor.Unit].Range;
            string status = distance > range ? "尚需接近" : "已在攻击范围";
            if (actor.Unit == UnitType.Archer && !Melee(actor, target) && Covered(actor, target)) status = "目标受盾掩护";
            if (actor.Unit == UnitType.Cavalry && Braced(target, actor)) status = "正面枪阵可拦截";
            return FormattableString.Invariant($"边缘距离 {distance:0.#} / 攻击范围 {range:0.#}　{status}");
        }

        private decimal ApproachReach(FieldSquad s, int ticks) => ticks * rules.Units[(int)s.Unit].Speed *
            (s.DirectedCharge ? rules.Tactics.CavalrySprint : 1) * (TerrainAt(s)?.SpeedFactor ?? 1);

        private FieldSquad? ReinforcementTarget(FieldSquad reserve)
        {
            var allies = Army(reserve.Side).Squads.Where(s => s != reserve && s.Active && (!TacticalBattle || !s.AwaitingArrival));
            if (TacticalBattle)
            {
                var threatened = allies.Where(s => s.Morale < rules.Ai.RallyBelow)
                    .OrderBy(s => s.Morale).ThenBy(s => Distance(reserve, s)).FirstOrDefault();
                if (threatened != null) return threatened;
            }
            return allies.OrderBy(s => Distance(reserve, s)).FirstOrDefault();
        }
    }
}
