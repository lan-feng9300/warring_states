using System;
using System.Linq;
using System.Collections.Generic;

namespace WarringStates.CampaignCore
{
    public sealed partial class Campaign
    {
        private IEnumerable<string> Neighbors(string city) => config.Roads.Where(e => e.Contains(city)).Select(e => e[0] == city ? e[1] : e[0]);
        private int Duration(string a, string b) => config.RoadDurations.TryGetValue(Pair(a, b), out int t) ? t : R.RoadTurns;
        private decimal Strength(Army a) => a.Soldiers * (1 + a.Training / 100) * (1 + a.Energy / 100m);
        private static void CancelMove(Army a) { a.To = ""; a.Remaining = 0; }
        public bool March(string armyId, string destination)
        {
            var a = Armies[armyId];
            if (a.To != "" || a.Soldiers <= 0 || !Neighbors(a.At).Contains(destination) ||
               AtPeace(a.Nation, Cities[destination].Owner) || Nations[a.Nation].Grain < a.Soldiers * R.MarchGrain) return false;
            a.To = destination; a.Remaining = a.JourneyTurns = TravelTurns(a.Nation,a.At,a.To);
            Events.Add($"{Turn} march {a.Id} {a.At} {destination}");
            return true;
        }

        private bool KeyIncome(string nation,string city) =>
            Cities[city].Owner==nation && (Cities.Values.Count(c=>c.Owner==nation)==1 ||
            (Cities[city].Site.Owner==nation && Cities[city].Site.Type=="Market"));

        private void QuarterlyAi()
        {
            foreach (var n in ActiveNations.Where(n => n.Id != PlayerNation))
            {
                if(n.Tier==NationTier.Minor){
                    SelectPolicy(n.Id,"Rest");
                    var guard=Armies.Values.First(a=>a.Nation==n.Id);
                    int need=config.MinorDoctrine.GuardBudget-guard.Soldiers;
                    if(need>0 && guard.At==n.CapitalCityId && n.Silver>R.SilverReserve && n.Grain>R.GrainReserve)
                        Recruit(guard.Id,need);
                    continue;
                }
                SelectPolicy(n.Id, n.Grain < R.GrainReserve ? "Rest" : "Arms");
                n.Train = n.Silver > R.SilverReserve && n.Grain > R.GrainReserve;
                var army = Armies.Values.Where(a => a.Nation == n.Id && a.To == "").OrderBy(a => a.Soldiers).FirstOrDefault();
                if (army == null) continue;
                if (n.Train) Recruit(army.Id, R.LevyLimit);
                else if (n.Grain < R.GrainReserve) Demobilize(army.Id, Math.Min(R.LevyLimit, Math.Max(0, army.Soldiers - R.MinGarrison)));
            }
        }

        private string MinorOrder(Army guard)
        {
            var n=Nations[guard.Nation];
            string seat=n.CapitalCityId;
            bool threatened=Armies.Values.Any(a=>a.To==seat && a.Nation!=n.Id && !AtPeace(n.Id,a.Nation));
            if(guard.At!=seat && threatened)
                return RouteTo(guard.Id,seat).FirstOrDefault()??"";
            var rule=config.MinorDoctrine;
            int phase=n.Id.Sum(ch=>(int)ch);
            if(threatened || n.Grain<rule.RaidGrainReserve || (Turn+phase)%rule.RaidIntervalTurns!=0)return "";
            var adjacent=Neighbors(guard.At).ToArray();
            if(guard.At==seat && Armies.Values.Any(enemy=>enemy.Nation!=n.Id && adjacent.Contains(enemy.At) &&
                enemy.To=="" && !AtPeace(n.Id,enemy.Nation) && Strength(enemy)>Strength(guard)))return "";
            return adjacent.FirstOrDefault(id=>Cities[id].Owner!=n.Id && !AtPeace(n.Id,Cities[id].Owner) &&
                !Armies.Values.Any(a=>a.Soldiers>0 && (a.At==id && a.To=="" || a.To==id)))??"";
        }

        private void OrderAiMoves()
        {
            // All candidates read the same visible snapshot before any AI order is issued.
            var reserved = new Dictionary<string, decimal>();
            var orders = new List<(Army army, string target)>();
            foreach (var a in Armies.Values.Where(a => a.Nation != PlayerNation && a.To == "" && a.Soldiers >= R.MinGarrison))
            {
                if (Nations[a.Nation].Grain < a.Soldiers * R.MarchGrain * R.RoadTurns) continue;
                if(Nations[a.Nation].Tier==NationTier.Minor){
                    string limited=MinorOrder(a);
                    if(limited!="")orders.Add((a,limited));
                    continue;
                }
                decimal best = R.IdleScore; string target = "";
                foreach (var city in Neighbors(a.At).OrderBy(id => id, StringComparer.Ordinal))
                {
                    var owner = Cities[city].Owner;
                    if (AtPeace(a.Nation, owner)) continue;
                    decimal garrison = Armies.Values.Where(b => b.At == city && b.To == "").Sum(Strength);
                    var incoming = Armies.Values.Where(b => b.To == city && b.Nation != a.Nation).Sum(Strength);
                    decimal score = 0;
                    if(owner==a.Nation && !KeyIncome(a.Nation,a.At) && garrison<Strength(a)/2 &&
                        Neighbors(city).Any(border=>Armies.Values.Any(enemy=>enemy.Nation!=owner && enemy.At==border &&
                            !AtPeace(owner,enemy.Nation) && Strength(enemy)>garrison)))
                        score=R.DefenseScore/2;
                    if (owner == a.Nation && incoming > garrison) score = R.DefenseScore;
                    bool lastCore = KeyIncome(owner,city);
                    if (owner != a.Nation && Strength(a) > R.AttackRatio * garrison * (lastCore ? R.CoreAttackMargin : 1))
                        score = R.AttackScore;
                    if (owner == a.Nation && lastCore && incoming>0) score=R.DefenseScore*2;
                    if (KeyIncome(a.Nation,a.At))
                    {
                        var home=Armies.Values.Where(b=>b.Nation==a.Nation && b.At==a.At && b.To=="").Sum(Strength);
                        reserved.TryGetValue(a.At,out var leaving);
                        if(home-leaving-Strength(a)<home*R.CoreReserveFraction) continue;
                    }
                    // Seed only breaks equivalent proposals, independent of process hash codes.
                    if (score > 0) score += ((uint)(seed + Turn + city.Sum(ch => (int)ch)) % 11) / 100m;
                    if (score > best) { best = score; target = city; }
                }
                if (target != "") { orders.Add((a, target)); reserved.TryGetValue(a.At,out var used); reserved[a.At]=used+Strength(a); }
            }
            foreach (var order in orders) March(order.army.Id, order.target);
        }

        private void ResolveMovement()
        {
            var moving = Armies.Values.Where(a => a.To != "").OrderBy(a => a.Id, StringComparer.Ordinal).ToArray();
            foreach (var a in moving)
            {
                var n = Nations[a.Nation]; var cost = a.Soldiers * R.MarchGrain;
                if (n.Grain < cost || AtPeace(a.Nation, Cities[a.To].Owner)) { CancelMove(a); continue; }
                Book(n, "行军/" + a.Id, grain: -cost);
                a.Energy = Math.Max(0, a.Energy - R.MarchFatigue); a.Remaining=Math.Max(0,a.Remaining-1);
            }
            foreach (var a in moving.Where(a => a.To != ""))
                foreach (var b in moving.Where(b => a.To != "" && b.To == a.At && b.At == a.To && b.Nation != a.Nation))
                {
                    if (AtPeace(a.Nation, b.Nation) || (decimal)a.Remaining/a.JourneyTurns + (decimal)b.Remaining/b.JourneyTurns > 1) continue;
                    Encounter(a, b, "intercept");
                }
            foreach (var a in moving.Where(a => a.To != "" && a.Remaining <= 0))
            {
                string dest = a.To;
                var gate=Cities[dest];
                if(gate.Site.Type=="Pass" && gate.Owner!=a.Nation && GateHp(gate)>0 &&
                    Armies.Values.Any(g=>g.At==dest && g.To=="" && g.Nation==gate.Owner && g.Soldiers>0))
                {
                    gate.GateDamage+=Math.Min(GateHp(gate),config.Construction.BreachPerTurn);
                    if(GateHp(gate)>0)continue;
                }
                foreach (var b in Armies.Values.Where(b => b.To == "" && b.At == dest && b.Nation != a.Nation && b.Soldiers > 0).ToArray())
                {
                    if (AtPeace(a.Nation, b.Nation)) { CancelMove(a); break; }
                    if (Encounter(a, b, "arrival") != a) break;
                }
                if (a.To == "") continue;
                var c = Cities[dest];
                if (AtPeace(a.Nation, c.Owner)) { CancelMove(a); continue; }
                if (c.Owner != a.Nation)
                {
                    TransferCity(c,a.Nation);
                    Events.Add($"{Turn} capture {a.Id} {dest}");
                }
                a.At = dest; CancelMove(a);
            }
        }

        private Army? Encounter(Army a, Army b, string kind)
        {
            var winner = Strength(a) > Strength(b) ? a : b;
            var loser = winner == a ? b : a;
            var id = Turn + "/" + Pair(a.Id, b.Id);
            if (fieldResolver!=null && (a.Nation==PlayerNation || b.Nation==PlayerNation)){
                var result=fieldResolver(a,b,kind);
                result.Attacker.Validate(a.Soldiers);
                result.Defender.Validate(b.Soldiers);
                if(result.WinnerId!="" && result.WinnerId!=a.Id && result.WinnerId!=b.Id)throw new ArgumentException("Unknown winning army");
                result.AttackerDeeds?.Validate(result.WinnerId==b.Id,result.Attacker.Captured);
                result.DefenderDeeds?.Validate(result.WinnerId==a.Id,result.Defender.Captured);
                if(!battles.Add(id))throw new InvalidOperationException("Duplicate field engagement: "+id);
                PostDeeds(a,b,result.AttackerDeeds,a.To==""?a.At:a.To);
                PostDeeds(b,a,result.DefenderDeeds,a.To==""?a.At:a.To);
                PostFieldLosses(a,result.Attacker);
                PostFieldLosses(b,result.Defender);
                if(result.WinnerId==""){
                    CancelMove(a);CancelMove(b);
                    Events.Add($"{Turn} {kind} draw {a.Id} {b.Id}");
                    return null;
                }
                winner=result.WinnerId==a.Id?a:b;
                loser=winner==a?b:a;
            }else ApplyEncounter(id, winner.Id, loser.Id);
            Events.Add($"{Turn} {kind} {winner.Id} {loser.Id}");
            var contested = loser.To == "" ? loser.At : loser.To;
            CancelMove(loser);
            var safe = Cities.Values.FirstOrDefault(c => c.Owner == loser.Nation && c.Site.Id != contested);
            if (safe != null) loser.At = safe.Site.Id;
            else { Nations[loser.Nation].Dispersed += loser.Soldiers; loser.Soldiers = 0; }
            return winner;
        }

        // Phase 1 fixed result adapter. Each result consumes only existing soldiers.
        public bool ApplyEncounter(string id, string winner, string loser)
        {
            var w = Armies[winner]; var l = Armies[loser];
            if (string.IsNullOrWhiteSpace(id) || w.Nation == l.Nation || AtPeace(w.Nation, l.Nation) || !battles.Add(id)) return false;
            Casualties(w, R.WinnerLoss, false); Casualties(l, R.LoserLoss, true);
            Audit(); return true;
        }

        private void Casualties(Army a, decimal rate, bool defeated)
        {
            int loss = (int)(a.Soldiers * rate);
            var prisoner = defeated ? R.PrisonerShare : 0m;
            var shares = new[] { R.DeadShare, R.HeavyShare, R.DisperseShare, prisoner, 1 - R.DeadShare - R.HeavyShare - R.DisperseShare - prisoner };
            var counts = shares.Select(s => (int)(loss * s)).ToArray();
            foreach (int i in Enumerable.Range(0, counts.Length).OrderByDescending(i => loss * shares[i] - counts[i]).Take(loss - counts.Sum())) counts[i]++;
            a.Soldiers -= loss; Dead += counts[0];
            var n = Nations[a.Nation]; n.Dispersed += counts[2]; n.Prisoners += counts[3];
            Queue(a, counts[1], R.HeavyRecoveryMonths); Queue(a, counts[4], R.RecoveryMonths);
        }

        private void Queue(Army a, int count, int months)
        {
            if (count > 0) Injuries.Add(new Injury { Army = a.Id, Count = count, InitialCount=count, DueMonth = Month + Math.Max(1, (int)Math.Ceiling(months / (1 + Bonus(Nations[a.Nation], "Military")))) });
        }
    }
}
