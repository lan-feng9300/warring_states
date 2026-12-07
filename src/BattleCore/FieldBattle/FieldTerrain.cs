using System;
using System.Linq;

namespace WarringStates.BattleCore.FieldBattle
{
    public sealed class CoverPatch
    {
        public decimal Left, Right, Near, Far, SpeedFactor;
        public int AmbushTicks;
        internal bool Contains(FieldSquad s) => s.X >= Left && s.X <= Right && s.Y >= Near && s.Y <= Far;
        internal CoverPatch Freeze(DeploymentRules d)
        {
            if (Left < 0 || Right > d.Columns*d.Cell || Near < 0 || Far > d.Depth || Left >= Right ||
                Near >= Far || SpeedFactor <= 0 || SpeedFactor > 1 || AmbushTicks < 1)
                throw new ArgumentException("Invalid woodland patch.");
            return (CoverPatch)MemberwiseClone();
        }
    }

    public sealed partial class FieldBattleSimulation
    {
        private readonly CoverPatch[] cover;
        private CoverPatch? TerrainAt(FieldSquad s) => Array.Find(cover, p => p.Contains(s));
        private void RefreshCover(FieldSquad s)
        {
            var patch = TerrainAt(s);
            if (s.Concealed && patch == null) s.AmbushUntil = Tick + s.CoverWindow - 1;
            s.Concealed = patch != null && s.Active &&
                !Enemy(s.Side).Squads.Any(foe=>foe.Active && Melee(s,foe));
            if (s.Concealed) s.CoverWindow = patch!.AmbushTicks;
        }
    }
}
