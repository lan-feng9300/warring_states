using System;
using System.Collections.Generic;
using System.Linq;

namespace WarringStates.BattleCore.FieldBattle
{
    public enum ImpactKind { Melee, Arrow, Stone }

    public readonly struct FieldImpact
    {
        public ImpactKind Kind { get; }
        public string Source { get; }
        public string Target { get; }
        public int Lost { get; }
        public decimal OriginX { get; }
        public decimal OriginY { get; }
        public FieldImpact(ImpactKind kind, string source, string target, int lost, decimal x, decimal y)
        {
            Kind=kind; Source=source; Target=target; Lost=lost; OriginX=x; OriginY=y;
        }
    }

    public enum ArmyFormation { None, Arrowhead, CraneWing, Ring }

    public sealed class TacticalRules
    {
        public decimal ArrowAttack, ArrowExposedLoss, WingAttack, CenterDefense, RingDefense, RingSpeed;
        public decimal HalfWidth, HalfDepth, PushPerTick, StoneRange, StoneRadius, StoneDamage;
        public decimal CavalrySprint = 1, AmbushSpeed = 1;
        public int AmbushSpeedTicks = 2;
        public int FullStoneCrew = 100;
        public int StoneReload, StoneFlight, HeavyLoss;
        public void Validate(DeploymentRules grid)
        {
            if (AmbushSpeed<1 || AmbushSpeedTicks<1 || CavalrySprint<1 || ArrowAttack<=0 || ArrowExposedLoss<1 || WingAttack<=0 || CenterDefense<=0 ||
                RingDefense<=0 || RingSpeed<=0 || HalfWidth<=0 || HalfDepth<=0 || PushPerTick<=0 ||
                HalfWidth*2>grid.Cell || HalfDepth*2>grid.Cell || StoneRange<=0 || StoneRadius<=0 ||
                FullStoneCrew<1 || StoneDamage<=0 || StoneReload<1 || StoneFlight<1 || HeavyLoss<1)
                throw new ArgumentException("Invalid command battle parameters.");
        }
    }

    public sealed class MusterStock
    {
        public int[] Available = Array.Empty<int>();
        public int Limit;
        public bool Allows(IEnumerable<SquadFixture> chosen)
        {
            var squads = chosen.ToArray();
            return Limit>0 && Available.Length==4 && Available.All(n=>n>=0) &&
                squads.All(s=>s.Soldiers>=0 && Enum.IsDefined(typeof(UnitType),s.Unit)) &&
                squads.Sum(s=>(long)s.Soldiers)<=Limit &&
                squads.GroupBy(s=>s.Unit).All(g=>g.Sum(s=>(long)s.Soldiers)<=Available[(int)g.Key]);
        }
    }

    public sealed partial class FieldBattleSimulation
    {
        private readonly bool commandBattle;
        private sealed class Stone
        {
            public FieldSquad Crew = null!;
            public decimal X,Y,Power;
            public int CrewAtLaunch;
            public int Impact;
        }
        private readonly List<Stone> stones = new List<Stone>();
        private decimal FormationFactor(FieldSquad s,FieldSquad f)
        {
            var p=rules.Tactics;
            var attack=Army(s.Side).Shape;
            var defense=Army(f.Side).Shape;
            decimal factor=attack==ArmyFormation.Arrowhead?p.ArrowAttack:
                attack==ArmyFormation.CraneWing && Lane(s.X)!=1?p.WingAttack:1;
            if(defense==ArmyFormation.Ring) factor/=p.RingDefense;
            if(defense==ArmyFormation.CraneWing && Lane(f.X)==1) factor/=p.CenterDefense;
            if(defense==ArmyFormation.Arrowhead && !Front(f,s)) factor*=p.ArrowExposedLoss;
            return factor;
        }

        // Move one axis at a time against occupied rectangles. Swept intervals stop fast units
        // crossing a stationary line. At contact stronger ranks can displace a weaker line.
        private void ResolveContact((decimal x,decimal y)[] desired)
        {
            var pos=squads.Select(s=>(x:s.X,y:s.Y)).ToArray();
            var p=rules.Tactics;
            bool Solid(int i)=>!squads[i].Routed && squads[i].Soldiers>0 && squads[i].Flight==FlightFate.None && Army(squads[i].Side).Stance!=Stance.Withdraw;
            decimal Slide(int i,bool lateral,decimal delta)
            {
                var origin=lateral?pos[i].x:pos[i].y;
                var across=lateral?pos[i].y:pos[i].x;
                decimal half=lateral?p.HalfWidth:p.HalfDepth;
                decimal cross=(lateral?p.HalfDepth:p.HalfWidth)*2;
                delta=Math.Max(half-origin,Math.Min((lateral?Width:rules.Deployment.Depth)-half-origin,delta));
                for(int j=0;j<squads.Length;j++)
                {
                    if(i==j || !Solid(j) || Math.Abs((lateral?pos[j].y:pos[j].x)-across)>=cross) continue;
                    decimal gap=(lateral?pos[j].x:pos[j].y)-origin;
                    var previousDelta=delta;
                    if(delta>0 && gap>0) delta=Math.Min(delta,Math.Max(0,gap-2*half));
                    if(delta<0 && gap<0) delta=Math.Max(delta,Math.Min(0,gap+2*half));
                    if(previousDelta!=delta)squads[i].BlockedBy=squads[j].Id;
                }
                if(lateral) pos[i].x+=delta; else pos[i].y+=delta;
                return delta;
            }
            for(int k=0;k<squads.Length;k++)
            {
                int i=Tick%2==0?k:squads.Length-1-k;
                if(!Solid(i)){pos[i]=desired[i];continue;}
                Slide(i,true,desired[i].x-pos[i].x);
                decimal dy=desired[i].y-pos[i].y;
                decimal moved=Slide(i,false,dy);
                var rank=squads[i];
                if(dy!=0 && moved==0 && rank.Bypass==null && rank.Target!=null && !InRange(rank,rank.Target)
                    && !rank.FallingBack && !rank.AwaitingArrival){
                    for(int j=0;j<squads.Length;j++){
                        decimal gap=(pos[j].y-pos[i].y)*Math.Sign(dy);
                        if(i==j || !Solid(j) || squads[j].Side!=rank.Side || gap<=0 || gap>2*p.HalfDepth ||
                            Math.Abs(pos[i].x-pos[j].x)>=2*p.HalfWidth)continue;
                        var lanes=new[]{pos[j].x-2*p.HalfWidth,pos[j].x+2*p.HalfWidth}
                            .Where(x=>x>=p.HalfWidth && x<=Width-p.HalfWidth)
                            .OrderBy(x=>Math.Abs(x-rank.Target.X));
                        foreach(decimal x in lanes){
                            var step=Math.Min(Math.Abs(dy),Math.Abs(x-pos[i].x))*Math.Sign(x-pos[i].x);
                            if(Slide(i,true,step)==0)continue;
                            rank.Bypass=squads[j];rank.BypassX=x;break;
                        }
                        break;
                    }
                }
            }
            for(int i=0;i<squads.Length;i++)for(int j=i+1;j<squads.Length;j++)
            {
                var a=squads[i];var b=squads[j];
                if(!a.Active||!b.Active||!Solid(i)||!Solid(j)||a.Side==b.Side)continue;
                decimal dx=pos[j].x-pos[i].x,dy=pos[j].y-pos[i].y;
                bool lateral=Math.Abs(dx)==2*p.HalfWidth && Math.Abs(dy)<2*p.HalfDepth;
                if(!lateral && !(Math.Abs(dy)==2*p.HalfDepth && Math.Abs(dx)<2*p.HalfWidth))continue;
                decimal pa=a.Soldiers*(1+a.Formation/100),pb=b.Soldiers*(1+b.Formation/100);
                if(pa==pb)continue;
                int winner=pa>pb?i:j,loser=pa>pb?j:i;
                var shove=p.PushPerTick*(pa-pb)/(pa+pb)*Math.Sign(lateral?dx:dy);
                var moved=Slide(loser,lateral,shove);
                Slide(winner,lateral,moved);
            }
            Array.Copy(pos,desired,pos.Length);
        }

        private void Artillery(List<Hit> hits)
        {
            var p=rules.Tactics;
            foreach(var army in armies)
            {
                var crew=army.Battery;
                if(crew==null || !crew.Active || crew.Concealed || army.Stance==Stance.Withdraw ||
                    Tick<army.NextStone)continue;
                var target=Enemy(army.Side).Squads.Where(f=>f.Active && !f.Concealed && Distance(crew,f)<=p.StoneRange)
                    .OrderByDescending(f=>f.Soldiers).FirstOrDefault();
                if(target==null)continue;
                army.NextStone=Tick+p.StoneReload;
                stones.Add(new Stone{Crew=crew,X=target.X,Y=target.Y,Impact=Tick+p.StoneFlight,CrewAtLaunch=crew.Soldiers,
                    Power=p.StoneDamage*Math.Min(1m,(decimal)crew.Soldiers/p.FullStoneCrew)});
                Log("StoneLaunch",crew,target,"投石车发射");
            }
            foreach(var shot in stones.Where(b=>b.Impact==Tick))
            {
                Log("StoneImpact",shot.Crew,null,"石弹落地");
                foreach(var f in Enemy(shot.Crew.Side).Squads.Where(s=>s.Active))
                {
                    var distance=Math.Abs(f.X-shot.X)+Math.Abs(f.Y-shot.Y);
                    if(distance<=p.StoneRadius) hits.Add(new Hit{Source=shot.Crew,Target=f,Kind=ImpactKind.Stone,OriginX=shot.X,OriginY=shot.Y,
                        Participants=shot.CrewAtLaunch, BasePower=shot.Power, Modifier=(1-distance/(p.StoneRadius+1))*FormationFactor(shot.Crew,f),
                        Damage=shot.Power*(1-distance/(p.StoneRadius+1))*FormationFactor(shot.Crew,f)});
                }
            }
            stones.RemoveAll(b=>b.Impact<=Tick);
        }
    }
}
