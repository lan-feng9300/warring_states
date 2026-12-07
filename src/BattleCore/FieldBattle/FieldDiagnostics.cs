using System;


namespace WarringStates.BattleCore.FieldBattle
{
    public sealed partial class FieldBattleSimulation
    {
        // Optional synchronous observer. Its output never enters the simulation or the player HUD.
        public Action<object>? Trace { get; set; }

        private void TraceAttack(Hit hit,int settled)
        {
            var s=hit.Source;
            var f=hit.Target;
            // Read sampled attributes from the hit, since another defender may already have settled.
            Trace?.Invoke(new {Tick, kind="damage",source=s.Id,target=f.Id,hit.Kind,hit.Participants,
                hit.BasePower,hit.Modifier,hit.Variation,hit.Damage,settled,hit.Cause,hit.Factors});
        }

        private void TraceState(string phase)
        {
            if(Trace==null)return;
            foreach(var s in squads){
                var army=Army(s.Side);
                var state=s.Flight!=FlightFate.None?s.Flight.ToString():s.Routed?"溃败":
                    army.Stance==Stance.Withdraw?"撤退":s.Reserve?"预备":s.Concealed?"隐蔽":
                    army.Battery==s?"砲位":s.AwaitingArrival?"增援":s.FallingBack?"回撤":
                    s.Holding?"坚守":s.Moved?"移动":s.Target==null?"无可见目标":
                    InRange(s,s.Target)?"射程内":"等待通道";
                Trace(new {Tick,kind="state",phase,s.Side,s.Id,s.Unit,s.Soldiers,s.X,s.Y,s.FacingOctant,
                    state,army.Stance,s.LocalCommandId,s.LocalFrom,s.LocalUntil,s.TargetId,
                    distance=s.Target==null?(decimal?)null:Reach(s,s.Target),s.Morale,s.Formation,s.Energy,
                    s.LastEffectiveAttack,s.BlockedBy,bypassing=s.Bypass?.Id,s.IntendedMove,s.Moved,s.Flight,s.Routed});
            }
        }
    }
}
