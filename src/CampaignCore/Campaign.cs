using System;
using System.Collections.Generic;
using System.Linq;

namespace WarringStates.CampaignCore
{
    public sealed partial class Campaign
    {
        public string BreakthroughPreview(General general)
        {
            int stars=General.Stars(general.Skill);
            var next=General.NextStar(general.Skill);
            if(!next.HasValue || next.Value>general.Potential)return general.Name+"已达潜力星阶";
            decimal gap=next.Value-general.Skill;
            var rate=config.FieldCourt.RatingGrowth;
            if(rate<=0 || gap>10*rate+config.FieldCourt.SpecialtyGrowth)
                return $"{general.Name}距 {stars+1} 星还差 {gap:0.##} 统军";
            decimal score=Math.Max(0,gap-config.FieldCourt.SpecialtyGrowth)/rate;
            return $"{general.Name}专长建功并获 {decimal.Ceiling(score*100)/100:0.##} 分可升 {stars+1} 星";
        }
        private readonly CampaignConfig config;
        private Rules R => config.Rules;
        private readonly Dictionary<string, int> truces = new Dictionary<string, int>();
        private readonly HashSet<string> battles = new HashSet<string>();
        private readonly int seed;
        public int Turn { get; private set; }
        public int Month => Turn / 3;
        public long Births { get; private set; }
        public long Dead { get; private set; }
        public long InitialPopulation { get; }
        public Dictionary<string, Nation> Nations { get; } = new Dictionary<string, Nation>();
        public Dictionary<string, City> Cities { get; } = new Dictionary<string, City>();
        public Dictionary<string, Army> Armies { get; } = new Dictionary<string, Army>();
        public List<Injury> Injuries { get; } = new List<Injury>();
        public List<Entry> Ledger { get; } = new List<Entry>();
        public List<string> Events { get; } = new List<string>();
        public long Population => Cities.Values.Sum(c => (long)c.People) + Armies.Values.Sum(a => (long)a.Soldiers)
            + Injuries.Sum(i => (long)i.Count) + Nations.Values.Sum(n => (long)n.Prisoners + n.Dispersed);

        public AcademyConfig Academy {get;}
        private readonly Dictionary<(string nation,string id),StartingTalent> staff = new Dictionary<(string,string),StartingTalent>();
        public int OfficerSkill(string nation,string id)=>staff.TryGetValue((nation,id),out var p)?p.Skill:config.Officers[id];
        public string PlayerNation {get;}
        public Campaign(CampaignConfig config, int seed,string playerNation="Han")
        {
            this.config = config;
            if(!config.Nations.Any(n=>n.Id==playerNation))throw new ArgumentException("Unknown player nation");
            PlayerNation=playerNation;
            config.Construction.Validate();
            config.FieldCourt.Validate();
            var youth=config.Nations.First(n=>n.Id==playerNation).Roster.FirstOrDefault(p=>p.Id=="Premier");
            Academy=youth==null?config.Academy:config.Academy.For(youth);
            YouthHired=Academy.StartsAtCourt;
            this.seed = seed;
            if (R.PeaceCooldownTurns < 36 || R.PeaceCooldownTurns > 72 || R.PeaceCooldownTurns <= R.TruceTurns || R.PacifyMonths < 3 || R.PacifyMonths > 6 || R.RoadTurns < 1 ||
                R.HeavyShare + R.DeadShare + R.PrisonerShare + R.DisperseShare > 1 ||
                !config.Policies.ContainsKey("Balanced")) throw new ArgumentException("Invalid campaign rules");
            if(config.MinorDoctrine.RaidIntervalTurns<=0 || config.MinorDoctrine.GuardBudget<=0 || config.MinorDoctrine.RaidGrainReserve<0)throw new ArgumentException("Invalid minor doctrine");
            foreach (var n in config.Nations)
            {
                Nations.Add(n.Id, new Nation { Id = n.Id, Tier=n.Tier, CapitalCityId=string.IsNullOrEmpty(n.CapitalCityId)?n.Base:n.CapitalCityId, Silver = n.Silver, Grain = n.Grain, Stability = n.Stability });
                AddArmy(n.Id, "1", n.Front, n.First);
                if(n.Second>0) AddArmy(n.Id, "2", n.Base, n.Second);
                foreach(var person in n.Roster){
                    staff.Add((n.Id,person.Id),person);
                    RegisterGeneral(n.Id,person);
                    if(person.StartingPost!="")Nations[n.Id].Posts.Add(person.StartingPost,person.Id);
                    if(person.Id=="Commander")Armies[n.Id+"1"].Commander=person.Name;
                }
                if(n.Training.HasValue) foreach(var army in Armies.Values.Where(a=>a.Nation==n.Id)) army.Training=n.Training.Value;
            }
            foreach (var c in config.Cities)
            {
                if (!Nations.ContainsKey(c.Owner)) throw new ArgumentException("Unknown city owner");
                Cities.Add(c.Id, new City { Site = c, Owner = c.Owner, People = c.People });
            }
            if (Nations.Values.Any(n=>!Cities.TryGetValue(n.CapitalCityId,out var seat) || seat.Owner!=n.Id) || config.Roads.Any(e => e.Length != 2 || e[0] == e[1] || e.Any(id => !Cities.ContainsKey(id))) ||
                Armies.Values.Any(a => !Cities.ContainsKey(a.At) || Cities[a.At].Owner != a.Nation))
                throw new ArgumentException("Invalid deployment or road");
            InitialPopulation = Population;
            Audit();
        }

        private void AddArmy(string nation, string suffix, string at, int count)
        {
            var id = nation + suffix;
            Armies.Add(id, new Army { Id = id, Nation = nation, At = at, Soldiers = count, Energy = R.EnergyStart, Training = R.TrainingStart });
        }

        private void Book(Nation n, string reason, decimal silver = 0, decimal grain = 0, int stability = 0)
        {
            if (n.Silver + silver < 0 || n.Grain + grain < 0) throw new InvalidOperationException("Unfunded posting");
            var end = Math.Max(0, Math.Min(100, n.Stability + stability));
            Ledger.Add(new Entry { Turn = Turn, Nation = n.Id, Reason = reason, Silver = silver, Grain = grain, Stability = end - n.Stability });
            n.Silver += silver; n.Grain += grain; n.Stability = end;
        }

        public bool CanAppoint(string nation, string post, string person)
        {
            var n = Nations[nation];
            if (generals.TryGetValue(nation+"/"+person,out var general) && (general.Nation!=nation || general.HeldBy!="" || Armies.Values.Any(a=>a.CommanderKey==general.Key)))return false;
            if (person=="Premier" && (!YouthHired || post!="Premier")) return false;
            if (nation != PlayerNation || !config.Officers.ContainsKey(post) || !config.Officers.ContainsKey(person) ||
                n.Posts.Any(x => x.Key != post && x.Value == person)) return false;
            return true;
        }
        public bool Appoint(string nation,string post,string person)
        {
            if(!CanAppoint(nation,post,person))return false;
            Nations[nation].Posts[post] = person;
            return true;
        }

        public string OfficeHolder(string nation,string post) => Nations[nation].Posts.TryGetValue(post,out var holder)?holder:"";

        public bool Vacate(string nation, string post) => Nations[nation].Posts.Remove(post);

        private decimal Bonus(Nation n, string post) => n.Posts.TryGetValue(post, out var person)
            ? R.OfficeBonus * OfficerSkill(n.Id,person) / 100 * (post == person ? 1m : 0.5m) : 0;

        public bool SelectPolicy(string nation, string policy)
        {
            var n = Nations[nation];
            if (Turn % 36 != 0 || n.PolicyYear == Month / 12 || !config.Policies.ContainsKey(policy)) return false;
            n.Policy = policy; n.PolicyYear = Month / 12;
            return true;
        }

        public void SetTraining(string nation, bool enabled) => Nations[nation].Train = enabled;

        private decimal GeniusStrength(Nation n) => n.Id==PlayerNation && YouthHired && OfficeHolder(n.Id,"Premier")=="Premier" ? YouthSkill/100 : 0;
        public int MonthlyLevyLimit(string nation)
        {
            var n=Nations[nation];
            return (int)(R.LevyLimit*config.Policies[n.Policy].Levy*(1+Bonus(n,"Military")+GeniusStrength(n)*config.Academy.LevyWeight));
        }
        public int Recruit(string armyId, int requested)
        {
            var a = Armies[armyId]; var c = Cities[a.At]; var n = Nations[a.Nation];
            if (requested <= 0 || a.To != "" || c.Owner != n.Id) return 0;
            int limit = MonthlyLevyLimit(n.Id);
            int count = Math.Min(requested, Math.Min(limit, c.People));
            if (count == 0 || n.Silver < count * R.LevyCost || levied.Contains((Month, armyId))) return 0;
            levied.Add((Month, armyId));
            Book(n, "动员", -count * R.LevyCost);
            a.Training = (a.Training * a.Soldiers + R.LevyTraining * count) / (a.Soldiers + count);
            a.Soldiers += count; c.People -= count;
            return count;
        }
        private readonly HashSet<(int, string)> levied = new HashSet<(int, string)>();

        public int Demobilize(string armyId, int requested)
        {
            var a = Armies[armyId]; var c = Cities[a.At];
            if (a.To != "" || c.Owner != a.Nation || requested <= 0) return 0;
            int count = Math.Min(requested, a.Soldiers);
            a.Soldiers -= count; c.People += count;
            return count;
        }

        private static string Pair(string a, string b) => string.CompareOrdinal(a, b) < 0 ? a + "/" + b : b + "/" + a;
        public bool Allied(string a,string b)=>a!=b && config.Alliances.Any(pair=>pair.Contains(a) && pair.Contains(b));
        public bool AtPeace(string a, string b) => Allied(a,b) || truces.TryGetValue(Pair(a, b), out int end) && Turn < end;
        public int PeaceWait(string a,string b) => truces.TryGetValue(Pair(a,b),out var end)
            ? Math.Max(0,end-R.TruceTurns+R.PeaceCooldownTurns-Turn) : 0;

        public decimal PeaceQuote(string from,string to)
        {
            decimal force(string id) => Armies.Values.Where(a=>a.Nation==id).Sum(a=>(decimal)a.Soldiers);
            int losses=Cities.Values.Count(c=>c.Site.Owner==from && c.Owner!=from);
            var advantage=Math.Max(0,force(to)/Math.Max(1,force(from))-1);
            return decimal.Ceiling(R.TrucePrice*(1+advantage*R.AdvantageSurcharge+losses*R.LostCitySurcharge));
        }
        public bool OfferPeace(string from, string to, decimal price)
        {
            var n = Nations[from];
            if (!ForeignCandidates(from).Contains(to) || Allied(from,to) || PeaceWait(from, to)>0 || price < PeaceQuote(from,to) || n.Silver < price) return false;
            Book(n, "和议", -price); Book(Nations[to], "和议", price);
            truces[Pair(from, to)] = Turn + R.TruceTurns;
            Events.Add($"{Turn} peace {from} {to}");
            foreach (var a in Armies.Values.Where(a => a.To != "" && Pair(a.Nation, Cities[a.To].Owner) == Pair(from, to))) CancelMove(a);
            return true;
        }

        private Func<Army,Army,string,CampaignFieldResult>? fieldResolver;
        public void AdvanceTurn(Func<Army,Army,string,CampaignFieldResult> resolve){
            fieldResolver=resolve;
            try{AdvanceTurn();}finally{fieldResolver=null;}
        }

        private void PostFieldLosses(Army army,FieldLosses losses){
            army.Soldiers-=losses.Dead+losses.Light+losses.Heavy+losses.Captured+losses.Escaped;
            Dead+=losses.Dead;
            Queue(army,losses.Light,R.RecoveryMonths);
            Queue(army,losses.Heavy,R.HeavyRecoveryMonths);
            Nations[army.Nation].Prisoners+=losses.Captured;
            Nations[army.Nation].Dispersed+=losses.Escaped;
        }

        public void AdvanceTurn()
        {
            if (Turn % 9 == 0) QuarterlyAi();
            ContinueExpeditions();
            OrderAiMoves();
            ResolveMovement();
            Turn++;
            if (Turn % 3 == 0) CloseMonth();
            Audit();
        }

        private void CloseMonth()
        {
            foreach (var n in ActiveNations)
            {
                WorkMonth(n);
                if(Month%12==0)Book(n,"王宫年度稳定",stability:(int)Bonus(n,Landmark.Palace));
                var p = config.Policies[n.Policy];
                var land = Cities.Values.Where(c => c.Owner == n.Id).ToArray();
                foreach (var c in land)
                {
                    var income=CityIncome(c);
                    Book(n,"产出/"+c.Site.Id,income.tax,income.grain);
                }
                var forces = Armies.Values.Where(a => a.Nation == n.Id).ToArray();
                int soldiers = forces.Sum(a => a.Soldiers);
                decimal pay = soldiers * R.Pay, food = soldiers * R.Rations * p.Rations;
                bool shortage = n.Silver < pay || n.Grain < food;
                if(shortage && soldiers>0)
                {
                    // Release the unfunded share back to residents; a zero balance cannot sustain troops indefinitely.
                    decimal funded=Math.Min(pay>0?n.Silver/pay:1,food>0?n.Grain/food:1);
                    var refuge=land.FirstOrDefault() ?? Cities[config.Nations.First(x=>x.Id==n.Id).Base];
                    foreach(var army in forces)
                    {
                        int leave=(int)decimal.Ceiling(army.Soldiers*(1-funded));
                        army.Soldiers-=leave; refuge.People+=leave;
                        if(army.Soldiers==0) CancelMove(army);
                    }
                }
                Book(n, "维持", -Math.Min(pay, n.Silver), -Math.Min(food, n.Grain), shortage ? -R.StabilityLoss : R.StabilityGain);
                if (shortage) Events.Add(FormattableString.Invariant($"{Turn} shortage {n.Id} unpaid={Math.Max(0, pay + Ledger[Ledger.Count - 1].Silver)} missingGrain={Math.Max(0, food + Ledger[Ledger.Count - 1].Grain)}"));
                foreach (var a in forces.Where(a => a.To == "" && a.Soldiers > 0))
                {
                    a.Energy = Math.Clamp(a.Energy + (shortage ? -R.RestGain : R.RestGain), 0, 100);
                    var cost = R.TrainingBudget * p.TrainingCost;
                    if (!shortage && n.Train && n.Silver >= cost && a.Training < R.GrowthCap)
                    {
                        Book(n, "训练/" + a.Id, -cost);
                        a.Training = Math.Min(R.GrowthCap, a.Training + R.TrainingGain * p.Training * (1 + Bonus(n, "Military")) * (1+CityBonus(Cities[a.At],"Fort")));
                    }
                }
                decimal education = decimal.Round(R.EducationBudget * p.EducationCost / (1 + Bonus(n, "Education")), 2);
                if (!shortage && land.Length > 0 && n.Silver >= education)
                {
                    Book(n, "培养", -education);
                    if(n.Id==PlayerNation) TeachMonth(n);
                    n.Learning += (1 + Bonus(n, "Education")) * (n.Policy == "Talent" ? 1 + config.TalentLearningBonus : 1);
                }
                foreach (var c in land)
                {
                    c.BirthRemainder += c.People * (R.BirthAnnual + p.ExtraBirthAnnual) * (1 + Bonus(n, "Agriculture")) / 12;
                    int births = (int)c.BirthRemainder; c.BirthRemainder -= births; c.People += births; Births += births;
                    if (c.PacifyLeft > 0) c.PacifyLeft--;
                }
                var home = land.FirstOrDefault();
                // Stateless refugees settle in their original capital under its current owner.
                var settlement = home ?? Cities[config.Nations.First(start => start.Id == n.Id).Base];
                settlement.People += n.Prisoners + n.Dispersed;
                n.Prisoners = 0; n.Dispersed = 0;
            }
            foreach (var i in Injuries.ToArray())
            {
                var army = Armies[i.Army];
                if (!Cities.Values.Any(c => c.Owner == army.Nation))
                {
                    Cities[army.At].People += i.Count;
                    Injuries.Remove(i);
                    continue;
                }
                if (army.To != "" || Cities[army.At].Owner != army.Nation) continue;
                i.ExtraRecovery+=Bonus(Nations[army.Nation],Landmark.DrillGround);
                decimal progress=Math.Clamp(Month+i.ExtraRecovery-i.DueMonth+1,0,1);
                int recovered=(int)(i.InitialCount*progress)-(i.InitialCount-i.Count);
                army.Soldiers+=recovered;i.Count-=recovered;
                if(i.Count==0) Injuries.Remove(i);
            }
        }

        public void Audit()
        {
            if (Population != InitialPopulation + Births - Dead || Cities.Values.Any(c => c.People < 0) ||
               Nations.Values.Any(n => n.Silver < 0 || n.Grain < 0 || n.Stability < 0 || n.Stability > 100) ||
               Armies.Values.Any(a => a.Soldiers < 0)) throw new InvalidOperationException("Campaign conservation failure at turn " + Turn);
        }
    }
}
