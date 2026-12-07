using System;
using System.Linq;

namespace WarringStates.BattleCore.FieldBattle
{
    public sealed partial class FieldBattleSimulation
    {
        private void MoveFormations()
        {
            var next = new (decimal x, decimal y)[squads.Length];
            for (int i = 0; i < squads.Length; i++)
            {
                var s = squads[i];
                var previous = s.Target;
                next[i] = (s.X, s.Y);
                s.ForestSortie=false;
                s.DirectedCharge = false;
                s.Moved = false;
                s.BlockedBy=null;
                s.Target = null;
                if (s.Flight != FlightFate.None || s.Soldiers == 0) continue;
                var a = Army(s.Side);
                var speed = rules.Units[(int)s.Unit].Speed * (TerrainAt(s)?.SpeedFactor ?? 1);
                if(commandBattle && a.Shape==ArmyFormation.Ring) speed*=rules.Tactics.RingSpeed;
                if (a.Stance == Stance.Withdraw || s.Routed)
                {
                    next[i] = Towards(s, s.X, Home(s), rules.End.EscapeSpeed);
                    continue;
                }
                if (s.Reserve) continue;
                var local = Tick >= s.LocalFrom && Tick < s.LocalUntil ? s.Local : null;
                var enemies = Enemy(s.Side).Squads.Where(f => f.Active && !f.Concealed);
                var marked = enemies.FirstOrDefault(f => f.Id == s.OrderedTarget);
                if (local == CommandType.Charge && s.OrderedTarget != null && marked == null)
                {
                    local = null;
                    s.LocalUntil = Tick;
                }
                s.DirectedCharge = commandBattle && s.Unit==UnitType.Cavalry && local==CommandType.Charge && marked!=null && !s.AwaitingArrival;
                if(s.DirectedCharge){
                    speed*=rules.Tactics.CavalrySprint;
                    if(Tick==s.LocalFrom && s.Concealed){
                        s.SortieUntil=Tick+rules.Tactics.AmbushSpeedTicks;
                        Log("ForestSortie",s,marked,"伏骑出林");
                    }
                    s.ForestSortie=Tick<s.SortieUntil;
                    if(s.ForestSortie)speed*=rules.Tactics.AmbushSpeed;
                }
                s.Holding = local == CommandType.Hold || (local == null && a.Stance == Stance.Steady);
                s.FallingBack = local == CommandType.FallBack;
                s.Flanking = s.Unit == UnitType.Cavalry && a.Stance == Stance.Flank && !s.Holding && !s.FallingBack;
                if (local == CommandType.Charge && s.OrderedZone.HasValue)
                    enemies = enemies.Where(f => Lane(f.X) == (int)s.OrderedZone.Value);
                s.Target = (local == CommandType.Charge ? marked : null) ?? enemies.OrderBy(f => Reach(s,f)).ThenBy(f=>Distance(s,f)).FirstOrDefault();
                if (s.Target != previous) s.RunUp = 0;
                if (commandBattle && a.Battery==s) continue;
                if (s.CoverObjective != null)
                {
                    var patch = s.CoverObjective;
                    next[i] = Towards(s,(patch.Left+patch.Right)/2,(patch.Near+patch.Far)/2,speed);
                    s.Target = null;
                }
                else if (s.Concealed && !s.Holding && !s.FallingBack && !s.AwaitingArrival && s.Target != null)
                    next[i] = Towards(s,s.Target.X,s.Target.Y,speed);
                else if (s.FallingBack)
                    next[i] = Towards(s, s.X, Home(s), speed);
                else if (s.AwaitingArrival)
                {
                    var ally = ReinforcementTarget(s);
                    s.SupportTarget = ally;
                    if (ally != null) next[i] = Towards(s, ally.X, ally.Y, speed);
                    else
                    {
                        s.AwaitingArrival = false;
                        if (s.Target != null && !s.Holding) next[i] = Approach(s, s.Target, speed);
                    }
                }
                else if (s.Target != null && !s.Holding)
                    next[i] = Approach(s, s.Target, speed);
                else if (local == CommandType.Charge && s.OrderedZone.HasValue)
                    next[i] = Towards(s, GateX((int)s.OrderedZone.Value), rules.Deployment.Depth / 2, speed);
                // Advance along the current file under an offensive stance without reading hidden positions.
                else if (s.Target==null && !s.Holding && !s.FallingBack && local!=CommandType.Charge)
                    next[i]=Towards(s,s.X,Home(s)==0?rules.Deployment.Depth:0,speed);
            }
            // Contact pressure can displace a stationary rank; only a voluntary step breaks its brace.
            for(int i=0;i<squads.Length;i++)squads[i].IntendedMove=next[i].x!=squads[i].X || next[i].y!=squads[i].Y;
            if(commandBattle) ResolveContact(next);
            for (int i = 0; i < squads.Length; i++)
            {
                var s = squads[i];
                decimal travel = Math.Abs(s.X - next[i].x) + Math.Abs(s.Y - next[i].y);
                s.Moved = travel > 0;
                s.X = next[i].x;
                s.Y = next[i].y;
                if ((s.Routed || Army(s.Side).Stance == Stance.Withdraw) && s.Y == Home(s) && s.Soldiers > 0)
                {
                    if(s.Flight==FlightFate.None)Log("Escape",s,null,s.Routed?"溃兵抵达后界":"撤退抵达后界");
                    s.Flight = FlightFate.Escaped;
                }
                if (s.Unit == UnitType.Cavalry && travel >= rules.Combat.RunSpeed && !s.FallingBack && !s.Holding)
                    s.RunUp++;
                else if (s.Target == null || !s.Moved || s.FallingBack || s.Holding) s.RunUp = 0;
            }
            foreach (var s in squads) RefreshCover(s);
            // Visibility and range can change for both sides in the same movement phase.
            foreach(var s in squads.Where(s=>s.Active && !s.Concealed && Army(s.Side).Stance!=Stance.Withdraw)){
                bool invalid=s.Target==null || !s.Target.Active || s.Target.Concealed;
                if(!invalid && InRange(s,s.Target!))continue;
                bool ordered=Tick>=s.LocalFrom && Tick<s.LocalUntil && s.Local==CommandType.Charge;
                if(!invalid && ordered && s.OrderedTarget!=null)continue;
                var nearby=Enemy(s.Side).Squads.Where(f=>f.Active && !f.Concealed && InRange(s,f) &&
                    (!ordered || !s.OrderedZone.HasValue || Lane(f.X)==(int)s.OrderedZone.Value))
                    .OrderBy(f=>Reach(s,f)).ThenBy(f=>Distance(s,f)).FirstOrDefault();
                if(invalid || nearby!=null){
                    if(s.Target!=nearby)s.RunUp=0;
                    s.Target=nearby;
                }
            }
            if (TacticalBattle)
            {
                foreach (var bow in squads.Where(s => s.Active && !s.Concealed && s.Unit == UnitType.Archer &&
                    s != Army(s.Side).Battery && !s.FallingBack && Army(s.Side).Stance != Stance.Withdraw))
                {
                    var seen = Enemy(bow.Side).Squads.Where(f => f.Active && !f.Concealed);
                    // A nearby attacker can spoil a volley even if a distant unit was marked.
                    var close = seen.Where(f => Melee(bow, f)).OrderBy(f => Distance(bow, f)).FirstOrDefault();
                    if (close != null) bow.Target = close;
                    else if (Army(bow.Side).Stance == Stance.Assault && !bow.Holding && !ActiveChargeOrder(bow) &&
                        (bow.Target == null || !InRange(bow, bow.Target) || Covered(bow, bow.Target)))
                    {
                        var exposed = seen.Where(f => InRange(bow, f) && !Covered(bow, f))
                            .OrderBy(f => Reach(bow, f)).FirstOrDefault();
                        if (exposed != null) bow.Target = exposed;
                    }
                }
            }
            // A front rank in physical contact can intercept a charge aimed at the rear.
            foreach (var s in squads.Where(s=>s.DirectedCharge && s.Target!=null && !Melee(s,s.Target))){
                var screen=Enemy(s.Side).Squads.Where(f=>f.Active && !f.Concealed && Reach(s,f)==0)
                    .OrderBy(f=>Distance(s,f)).FirstOrDefault();
                if(screen!=null)s.Target=screen;
            }
            foreach (var s in squads.Where(s => s.Active && s.AwaitingArrival))
            {
                if (TacticalBattle && s.SupportTarget != null && Distance(s, s.SupportTarget) > rules.Deployment.SupportRadius) continue;
                var near = Army(s.Side).Squads.Where(f => f != s && f.Active && Distance(s, f) <= rules.Deployment.SupportRadius).ToArray();
                if (near.Length == 0) continue;
                s.AwaitingArrival = false;
                foreach (var f in near)
                {
                    var before = f.Morale;
                    f.Morale = Stat(before + rules.Command.ReserveMorale);
                    Log("ReserveArrival", s, f, "预备队首次抵达").MoraleDelta = f.Morale - before;
                }
            }
        }

        private (decimal x, decimal y) Approach(FieldSquad s, FieldSquad foe, decimal speed)
        {
            var range = rules.Units[(int)s.Unit].Range;
            if(s.DirectedCharge && !s.Flanking){
                var direct=Towards(s,foe.X,foe.Y,speed);
                int forward=Math.Sign(foe.Y-s.Y);
                var p=rules.Tactics;
                decimal clearance=2*p.HalfWidth;
                foreach(var ally in Army(s.Side).Squads.Where(a=>a!=s && a.Active)
                    .OrderBy(a=>Distance(s,a))){
                    decimal ahead=(ally.Y-s.Y)*forward;
                    if(forward==0 || ahead<=-2*p.HalfDepth || ahead>speed+2*p.HalfDepth ||
                        Math.Abs(ally.X-s.X)>clearance+speed ||
                        Math.Min(s.X,direct.x)>=ally.X+clearance || Math.Max(s.X,direct.x)<=ally.X-clearance)continue;
                    decimal left=ally.X-clearance,right=ally.X+clearance;
                    decimal lane=right>Width-p.HalfWidth || (left>=p.HalfWidth && Math.Abs(left-s.X)<Math.Abs(right-s.X))?left:right;
                    if(Math.Abs(ally.X-s.X)>=clearance)return Towards(s,s.X,foe.Y,speed);
                    return Towards(s,lane,s.Y,speed);
                }
            }
            if(commandBattle && s.Bypass!=null){
                var ally=s.Bypass;
                int forward=Math.Sign(foe.Y-s.Y);
                if(!ally.Active || InRange(s,foe) || forward==0 || (s.Y-ally.Y)*forward>=2*rules.Tactics.HalfDepth)
                    s.Bypass=null;
                else if(Math.Abs(s.X-ally.X)<2*rules.Tactics.HalfWidth && s.X!=s.BypassX)
                    return Towards(s,s.BypassX,s.Y,speed);
                else return Towards(s,s.X,foe.Y,speed);
            }
            if (s.Flanking)
            {
                if (s.FlankTarget != foe)
                {
                    s.FlankTarget = foe;
                    decimal offset = rules.Deployment.FlankOffset * (s.X <= Width / 2 ? -1 : 1);
                    s.FlankX = Math.Max(commandBattle ? rules.Tactics.HalfWidth : 0, Math.Min(Width - (commandBattle ? rules.Tactics.HalfWidth : 0), foe.X + offset));
                    s.PastFlank = false;
                    s.OnFlankLane = false;
                }
                if (s.X == s.FlankX) s.OnFlankLane = true;
                if (!s.OnFlankLane) return Towards(s, s.FlankX, s.Y, speed);
                var behind = Math.Max(0, Math.Min(rules.Deployment.Depth, foe.Y + s.Direction * rules.Deployment.MeleeRange));
                if ((behind - s.Y) * s.Direction <= 0) s.PastFlank = true;
                if (!s.PastFlank) return Towards(s, s.FlankX, behind, speed);
            }
            else s.FlankTarget = null;
            if (InRange(s, foe)) return (s.X, s.Y);
            // Both sides sample the same positions. Leave half a melee reach for an oncoming opponent.
            return Towards(s, foe.X, foe.Y, Math.Min(speed, Distance(s, foe) - range / 2));
        }
    }
}
