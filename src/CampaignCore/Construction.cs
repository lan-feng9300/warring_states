using System;
using System.Collections.Generic;
using System.Linq;

namespace WarringStates.CampaignCore
{
    public enum Landmark { Palace, Academy, DrillGround, ImperialRoad }
    public sealed class Project
    {
        public string Site { get; internal set; } = "";
        public Landmark? Landmark { get; internal set; }
        public int Months { get; internal set; }
        public int Left { get; internal set; }
    }

    public sealed class ConstructionRules
    {
        public int[] LandmarkCost { get; set; } = Array.Empty<int>();
        public int[] CityCost { get; set; } = Array.Empty<int>();
        public int[] LandmarkMonths { get; set; } = Array.Empty<int>();
        public int[] CityMonths { get; set; } = Array.Empty<int>();
        public int BaseGateHp { get; set; }
        public int BreachPerTurn { get; set; }
        public Dictionary<string,decimal[]> Effects { get; set; } = new Dictionary<string,decimal[]>();
        internal void Validate()
        {
            if(new[]{CityCost,LandmarkCost,CityMonths,LandmarkMonths}.Any(a=>a.Length!=2 || a.Any(v=>v<=0)) ||
                BaseGateHp<=0 || BreachPerTurn<=0) throw new ArgumentException("Invalid construction budget");
            // Older balance files have no capital expansion curve; use their urban tax scale.
            if(!Effects.ContainsKey("Capital") && Effects.TryGetValue("Market",out var market))
                Effects["Capital"]=(decimal[])market.Clone();
            foreach(var key in new[]{"Capital","Palace","Academy","DrillGround","ImperialRoad","Farm","Market","Fort","Pass"})
                if(!Effects.TryGetValue(key,out var a) || a.Length!=3 || a[0]!=0 || a[1]<0 || a[2]<a[1])
                    throw new ArgumentException("Invalid construction effect: "+key);
        }
    }

    public sealed partial class Campaign
    {
        public const int ProjectLimit=2;
        public (int cost,int months,string reason) QuoteProject(string nation,string site,Landmark? landmark=null)
        {
            var c=Cities[site]; var n=Nations[nation]; var r=config.Construction;
            bool seat=c.Site.Id==n.CapitalCityId;
            bool capital=landmark.HasValue;
            if(c.Owner!=nation)return (0,0,"非本国城池");
            if(capital && !seat)return (0,0,"非合法营造地点");
            int level=landmark.HasValue?n.Landmarks[landmark.Value]:c.CityLevel;
            if(level>=3)return (0,0,capital?"地标已满级":"已至雄城");
            int cost=(capital?r.LandmarkCost:r.CityCost)[level-1], months=(capital?r.LandmarkMonths:r.CityMonths)[level-1];
            string reason="";
            if(n.Projects.Any(p=>p.Site==site && p.Landmark==landmark))reason="营造中";
            else if(c.PacifyLeft>0)reason="占领安抚中";
            else if(Armies.Values.Any(a=>a.To==site && a.Nation!=nation && a.Soldiers>0 && !AtPeace(nation,a.Nation)))reason="敌军围攻";
            else if(n.Projects.Count>=ProjectLimit)reason="全国工程已满";
            else if(n.Silver<cost)reason="国库不足";
            return (cost,months,reason);
        }
        public bool StartProject(string nation,string site,Landmark? landmark=null)
        {
            var q=QuoteProject(nation,site,landmark);
            if(q.reason!="")return false;
            var n=Nations[nation];
            Book(n,"营造/"+site+"/"+(landmark?.ToString()??"扩城"),-q.cost);
            n.Projects.Add(new Project{Site=site,Landmark=landmark,Left=q.months,Months=q.months});
            if(!landmark.HasValue)Cities[site].UpgradeMonthsLeft=q.months;
            return true;
        }

        private void WorkMonth(Nation nation)
        {
            foreach(var project in nation.Projects.ToArray())
            {
                var city=Cities[project.Site];
                project.Left--;
                if(!project.Landmark.HasValue)city.UpgradeMonthsLeft=project.Left;
                if(project.Left!=0)continue;
                if(project.Landmark.HasValue)nation.Landmarks[project.Landmark.Value]++;
                else city.CityLevel++;
                nation.Projects.Remove(project);
                Events.Add($"{Turn} complete {project.Site} {project.Landmark}");
            }
        }
        private void Sack(City c)
        {
            var n=Nations[c.Owner];
            n.Projects.RemoveAll(p=>p.Site==c.Site.Id);
            c.UpgradeMonthsLeft=0;
            c.CityLevel=Math.Max(1,c.CityLevel-1);
            c.GateDamage=0;
            if(n.CapitalCityId==c.Site.Id)
                foreach(var l in n.Landmarks.Keys.ToArray())n.Landmarks[l]=Math.Max(1,n.Landmarks[l]-1);
        }

        public decimal Effect(string type,int level)=>config.Construction.Effects[type][level-1];
        private decimal Bonus(Nation n,Landmark l)=>Effect(l.ToString(),n.Landmarks[l]);
        private decimal CityBonus(City c,string type)=>c.Site.Type==type?Effect(type,c.CityLevel):0;
        public int GateHp(City c)=>config.Construction.BaseGateHp+(int)CityBonus(c,"Pass")-c.GateDamage;
        public bool IsImperialRoad(string nation,string a,string b)=>Cities[a].Owner==nation && Cities[b].Owner==nation &&
            Nations[nation].Landmarks[Landmark.ImperialRoad]>=2;
        public int TravelTurns(string nation,string a,string b)
        {
            decimal baseTurns=Duration(a,b);
            if(IsImperialRoad(nation,a,b))baseTurns*=1-Bonus(Nations[nation],Landmark.ImperialRoad);
            return Math.Max(1,(int)decimal.Floor(baseTurns));
        }

        public (decimal tax,decimal grain) CityIncome(City city)
        {
            decimal yield=1-(1-R.InitialYield)*city.PacifyLeft/R.PacifyMonths;
            return IncomeAt(city,Nations[city.Owner],yield,city.CityLevel);
        }
        public (decimal tax,decimal grain) OccupationIncome(City city,string victor)
            =>IncomeAt(city,Nations[victor],R.InitialYield,Math.Max(1,city.CityLevel-1));

        private (decimal tax,decimal grain) IncomeAt(City city,Nation n,decimal yield,int level)
        {
            var policy=config.Policies[n.Policy];
            bool taxable=city.Site.Type=="Market" || city.Site.Type=="Capital";
            decimal bonus=taxable || city.Site.Type=="Farm"?Effect(city.Site.Type,level):0;
            var basis=city.People*yield*(1+(GeniusStrength(n)>0?0:Bonus(n,"Premier")));
            return (decimal.Round(basis*R.Tax*city.Site.Tax*policy.Tax*(1+Bonus(n,"Treasury")+GeniusStrength(n)*config.Academy.TaxWeight)*(1+(taxable?bonus:0)),2),
                decimal.Round(basis*R.Harvest*city.Site.Harvest*policy.Harvest*(1+Bonus(n,"Agriculture"))*(1+(city.Site.Type=="Farm"?bonus:0)),2));
        }
    }
}
