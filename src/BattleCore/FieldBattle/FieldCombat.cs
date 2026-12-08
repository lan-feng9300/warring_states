using System;
using System.Collections.Generic;
using System.Linq;

namespace WarringStates.BattleCore.FieldBattle
{
    public sealed partial class FieldBattleSimulation
    {
        public IReadOnlyList<FieldImpact> LastImpacts { get; private set; } = Array.Empty<FieldImpact>();

        private sealed class Hit
        {
            internal FieldSquad Source = null!, Target = null!;
            internal object? Factors;
            internal decimal Participants;
            internal decimal BasePower, Modifier, Variation=1;
            internal decimal Damage, Morale, Formation, OriginX, OriginY;
            internal ImpactKind Kind;
            internal string Cause = "";
            internal bool Highlight => Cause.Length > 0;
        }

        private decimal Reach(FieldSquad s,FieldSquad f) => commandBattle ?
            Math.Max(0,Math.Abs(s.X-f.X)-2*rules.Tactics.HalfWidth)+Math.Max(0,Math.Abs(s.Y-f.Y)-2*rules.Tactics.HalfDepth) : Distance(s,f);
        private bool InRange(FieldSquad s, FieldSquad f) => Reach(s, f) <= rules.Units[(int)s.Unit].Range;
        private bool Melee(FieldSquad s, FieldSquad f) => Reach(s, f) <= rules.Deployment.MeleeRange;
        private bool Braced(FieldSquad s, FieldSquad f) => s.Bracing &&
            s.Formation >= rules.Highlights[(int)UnitType.Spear].MinFormation && Front(s, f);
        private bool Charging(FieldSquad s) => s.Unit == UnitType.Cavalry && s.Active && !s.FallingBack &&
            s.Target != null && Melee(s, s.Target) && s.RunUp >= rules.Highlights[(int)UnitType.Cavalry].Prepare;

        private bool PressuredFlank(FieldSquad s) => Enemy(s.Side).Squads.Any(e => e.Active && !e.Concealed &&
            e.Target == s && Melee(s, e) && !Front(s, e));

        private bool WeakFront(FieldSquad f) => f.Formation <= rules.Combat.WeakFormation || f.Energy < rules.Combat.TiredEnergy;

        private bool PinnedOrDisordered(FieldSquad s, FieldSquad f) =>
            f.Formation <= rules.Combat.WeakFormation || Army(s.Side).Squads.Any(ally =>
                ally != s && ally.Active && ally.Target == f && Melee(ally, f));

        private bool Covered(FieldSquad archer, FieldSquad target)
        {
            if (TacticalBattle && target.Unit == UnitType.Shield && target.Formation >= rules.Combat.CoverFormation &&
                Front(target, archer)) return true;
            foreach (var shield in Army(target.Side).Squads.Where(s => s.Active && s.Unit == UnitType.Shield && s.Holding &&
                s.Formation >= rules.Combat.CoverFormation && Distance(s, target) <= rules.Deployment.SupportRadius && Front(s, archer)))
            {
                if (shield == target) return true;
                decimal dx = target.X - archer.X, dy = target.Y - archer.Y;
                decimal sx = shield.X - archer.X, sy = shield.Y - archer.Y;
                decimal length2 = dx * dx + dy * dy, dot = dx * sx + dy * sy, cross = dx * sy - dy * sx;
                decimal half = rules.Combat.CoverHalfWidth;
                if (dot > 0 && dot < length2 && cross * cross <= half * half * length2) return true;
            }
            return false;
        }

        private void ResolveCombat()
        {
            var hits = new List<Hit>();
            var engaged = new HashSet<FieldSquad>();
            foreach (var s in squads.Where(s => s.Active))
            {
                if(commandBattle && Army(s.Side).Battery==s)continue;
                var rule = rules.Highlights[(int)s.Unit];
                var f = s.Target;
                if (s.Unit == UnitType.Spear && s.Holding)
                {
                    s.Prepared = !s.IntendedMove && s.Formation >= rule.MinFormation ? s.Prepared + 1 : 0;
                    f = Enemy(s.Side).Squads.FirstOrDefault(c => Charging(c) && c.Target == s && Braced(s, c)) ?? f;
                }
                if (f == null || !f.Active || f.Concealed || s.Concealed || !InRange(s, f) || s.FallingBack || Army(s.Side).Stance == Stance.Withdraw)
                {
                    if (s.Unit != UnitType.Spear || !s.Holding) s.Prepared = 0;
                    continue;
                }
                engaged.Add(s);
                engaged.Add(f);
                hits.Add(SampleHit(s, f, rule));
            }
            if(commandBattle) Artillery(hits);
            // A run-up is consumed on contact, even when a brace cancels the charge.
            foreach (var h in hits.Where(h => h.Source.Unit == UnitType.Cavalry && Melee(h.Source, h.Target)))
                h.Source.RunUp = 0;
            // All attacks have now been sampled. Submit damage once per defender, with fractional carry.
            var impacts = new List<FieldImpact>();
            foreach (var group in hits.GroupBy(h => h.Target))
            {
                var f = group.Key;
                decimal total = group.Sum(h => h.Damage);
                decimal damage = total + f.DamageRemainder;
                int lost = (int)Math.Min(f.Soldiers, decimal.Floor(damage));
                f.DamageRemainder = damage - decimal.Floor(damage);
                f.Soldiers -= lost;
                if ((commandBattle || Trace != null) && total > 0)
                {
                    // Attribute the already-settled integer loss, including overkill and fractional carry.
                    decimal cumulative = 0;
                    int assigned = 0;
                    foreach (var hit in group)
                    {
                        cumulative += hit.Damage;
                        int share = (cumulative == total ? lost : (int)decimal.Floor(lost * (cumulative / total))) - assigned;
                        if (share>0)hit.Source.LastEffectiveAttack=Tick;
                        if (Trace != null) TraceAttack(hit, share);
                        if(share>0 && hit.Kind==ImpactKind.Stone && hit.Source.Active)
                            Direct(DirectorKind.StoneStrike,hit.Source,f,"挥手落砲，石雨撕开敌阵",impact:share);
                        if(share>0 && f==Army(f.Side).CommanderGuard && (f.Soldiers==0 || f.Morale>=rules.Combat.RoutBelow &&
                            f.Morale-lost*100m/f.Initial*rules.Combat.MoraleLossPerPercent<rules.Combat.RoutBelow) &&
                            hit==group.OrderByDescending(v=>v.Damage).First())
                            Direct(DirectorKind.GuardRout,hit.Source,f,"直取中军，敌帅旗阵溃散",true);
                        if (commandBattle && share > 0) impacts.Add(new FieldImpact(hit.Kind, hit.Source.Id, f.Id, share, hit.OriginX, hit.OriginY));
                        assigned += share;
                    }
                }
                decimal percent = lost * 100m / f.Initial;
                f.Morale = Stat(f.Morale - percent * rules.Combat.MoraleLossPerPercent);
                var reduction = f.Holding ? rules.Combat.SteadyFormationLoss : 1;
                f.Formation = Stat(f.Formation - percent * rules.Combat.FormationLossPerPercent * reduction);
                Trace?.Invoke(new {Tick,kind="attrition",f.Id,lost,percent,moraleLoss=percent*rules.Combat.MoraleLossPerPercent,
                    formationLoss=percent*rules.Combat.FormationLossPerPercent*reduction,f.Morale,f.Formation});
                foreach (var h in group.Where(h => h.Highlight)) CommitHighlight(h);
            }
            LastImpacts = impacts.ToArray();
            foreach (var s in squads.Where(s => s.Active))
            {
                var energyBefore=s.Energy;
                var formationBefore=s.Formation;
                if (engaged.Contains(s)) s.Energy = Stat(s.Energy - rules.Combat.EnergyCost);
                else if (!s.Moved)
                {
                    s.Energy = Stat(s.Energy + rules.Combat.IdleEnergy);
                    s.Formation = Stat(s.Formation + rules.Combat.IdleFormation);
                }
                if(Trace!=null && (s.Energy!=energyBefore || s.Formation!=formationBefore))
                    Trace(new {Tick,kind="recovery",s.Id,reason=engaged.Contains(s)?"接战消耗":"静止恢复",
                        energyDelta=s.Energy-energyBefore,formationDelta=s.Formation-formationBefore});
            }
            foreach (var a in armies.Where(a => a.Squads.Any(engaged.Contains)))
                a.Authority = Math.Min(rules.Command.AuthorityMax, a.Authority + rules.Command.EngagedGain);
        }

        private Hit SampleHit(FieldSquad s, FieldSquad f, HighlightRules rule)
        {
            var p = rules.Combat;
            var troop = rules.Units[(int)s.Unit];
            var a = Army(s.Side);
            decimal Effect(decimal stat) => p.BaseEffect + (1 - p.BaseEffect) * stat / 100;
            decimal multiplier = s.Holding ? p.SteadyDamage : a.Stance == Stance.Assault ? p.AssaultDamage : 1;
            bool covered = s.Unit == UnitType.Archer && !Melee(s, f) && Covered(s, f);
            if(commandBattle && s.Unit==UnitType.Archer && !Melee(s,f))
                Log("ArrowVolley",s,f,"弓列放箭");
            bool charge = Charging(s);
            bool blocked = charge && Braced(f, s);
            if (s.Unit == UnitType.Archer) multiplier *= Melee(s, f) ? p.ArcherMelee : covered ? p.ShieldBlock : 1;
            if(commandBattle) multiplier*=FormationFactor(s,f);
            if (charge) multiplier *= blocked ? p.BracedMultiplier : p.ChargeMultiplier;
            if(commandBattle && charge && !blocked) Direct(DirectorKind.CavalryContact,s,f,"催骑撞开敌阵");
            if(commandBattle && charge && !blocked) Log("CavalryContact",s,f,"骑队助跑接敌");
            if(s.DirectedCharge && Melee(s,f))s.LocalUntil=Tick+1;
            if(blocked) Direct(DirectorKind.ChargeBlocked,f,s,"立枪截住敌骑");
            if (blocked) Log("ChargeBlocked", f, s, "正面拒马取消冲锋爆发");
            decimal variation=1 + (2 * random.NextFraction() - 1) * p.Variation;
            decimal participants=s.Soldiers;
            if(commandBattle) participants*=charge && !blocked ? p.ChargeShare :
                s.Unit==UnitType.Archer && !Melee(s,f) ? p.RangedShare : p.FrontShare;
            var h = new Hit { Participants=participants, BasePower=participants*p.DamageRate,
                Modifier=multiplier, Variation=variation, Source = s, Target = f, OriginX = s.X, OriginY = s.Y,
                Kind = s.Unit == UnitType.Archer && !Melee(s,f) ? ImpactKind.Arrow : ImpactKind.Melee, Damage = participants * p.DamageRate * troop.Attack /
                rules.Units[(int)f.Unit].Defense * troop.Versus[(int)f.Unit] * Effect(s.Training) *
                Effect(s.Energy) * Effect(s.Formation) * Effect(s.Morale) * multiplier *
                variation };
            if (Trace!=null) h.Factors=new {troop.Attack, defense=rules.Units[(int)f.Unit].Defense,
                versus=troop.Versus[(int)f.Unit], training=Effect(s.Training),energy=Effect(s.Energy),
                formation=Effect(s.Formation),morale=Effect(s.Morale),s.Holding,a.Stance,covered,charge,blocked};
            bool window;
            string cause;
            switch (s.Unit)
            {
                case UnitType.Spear:
                    window = Braced(s, f) && Charging(f) && f.Target == s;
                    if (!s.Holding) s.Prepared = 0;
                    cause = "坚守迎击正面冲锋";
                    break;
                case UnitType.Shield:
                    window = !s.Holding && (a.Stance == Stance.Assault || ActiveChargeOrder(s)) &&
                        (TacticalBattle ? Front(s, f) : Front(f, s)) && WeakFront(f) && !PressuredFlank(s);
                    Prepare(s, f, window);
                    cause = "正面持续压迫弱阵";
                    break;
                case UnitType.Archer:
                    window = !s.Moved && !Melee(s, f) && !covered;
                    Prepare(s, f, window);
                    cause = "静止锁定且无盾遮护";
                    break;
                default:
                    window = charge && !blocked && !Front(f, s) && PinnedOrDisordered(s, f);
                    cause = "助跑侧击受牵制或破损编队";
                    break;
            }
            bool ambush = s.Unit == UnitType.Cavalry && s.AmbushUntil >= Tick && !Front(f, s) && Melee(s, f);
            if (ambush && (!TacticalBattle || (!blocked && Tick >= s.NextHighlight && s.Energy >= Math.Max(rule.Cost, rule.MinEnergy) && s.Formation >= rule.MinFormation)))
            {
                h.Cause = "林地伏骑侧后突袭";
                h.Morale = rule.Morale;
                h.Formation = rule.Formation;
                s.AmbushUntil = -1;
            }
            else if (window && (s.Unit == UnitType.Cavalry || s.Prepared >= rule.Prepare) &&
                Tick >= s.NextHighlight && s.Formation >= rule.MinFormation && s.Energy >= Math.Max(rule.Cost, rule.MinEnergy))
            {
                h.Cause = cause;
                h.Morale = rule.Morale;
                h.Formation = rule.Formation * (s.BuffUntil > Tick ? 1 + rules.Command.BreakthroughBonus : 1);
            }
            return h;
        }

        private static void Prepare(FieldSquad s, FieldSquad target, bool valid)
        {
            s.Prepared = valid ? (s.PreparedTarget == target ? s.Prepared + 1 : 1) : 0;
            s.PreparedTarget = target;
        }

        private bool ActiveChargeOrder(FieldSquad s) => s.Local == CommandType.Charge && Tick >= s.LocalFrom && Tick < s.LocalUntil;

        private void CommitHighlight(Hit h,string openingOrder="")
        {
            var s = h.Source;
            var f = h.Target;
            var rule = rules.Highlights[(int)s.Unit];
            s.NextHighlight = Tick + rule.Cooldown;
            if (TacticalBattle) s.Prepared = 0;
            s.Energy = Stat(s.Energy - rule.Cost);
            decimal morale = Math.Min(f.Morale, h.Morale), formation = Math.Min(f.Formation, h.Formation);
            f.Morale -= morale;
            f.Formation -= formation;
            var a = Army(s.Side);
            a.Counts[(int)s.Unit]++;
            a.Impact += morale + formation;
            var activeLocal = Tick >= s.LocalFrom && Tick < s.LocalUntil;
            var e = Log(s.Unit.ToString(), s, f, h.Cause, activeLocal ? s.LocalCommandId : "",
                formation > rule.Formation ? s.BuffCommandId : "",openingOrder);
            e.MoraleDelta = -morale;
            e.FormationDelta = -formation;
            var kind = s.Unit==UnitType.Cavalry ? DirectorKind.CavalryBreach : s.Unit==UnitType.Spear ? DirectorKind.SpearCounter :
                s.Unit==UnitType.Archer ? DirectorKind.ArrowStorm : DirectorKind.HeavyAdvance;
            var line = s.Unit==UnitType.Cavalry ? "率铁骑斜刺破阵" : s.Unit==UnitType.Spear ? "立枪如林，迎头截住敌骑" :
                s.Unit==UnitType.Archer ? "一声令下，箭雨覆阵" : "催动重步，踏开敌军阵线";
            Direct(kind,s,f,line,openingOrder!="" || s.Unit==UnitType.Cavalry || s.Unit==UnitType.Shield || f.Morale<rules.Combat.RoutBelow,e.ContributingCommandIds.FirstOrDefault()??"",morale+formation);
            highlights.Add(e);
        }
    }
}
