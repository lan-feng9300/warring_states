using Newtonsoft.Json;
using NUnit.Framework;
using WarringStates.CampaignCore;

namespace WarringStates.CampaignCore.Tests;

public class CampaignTests
{
    private static CampaignConfig Config() => JsonConvert.DeserializeObject<CampaignConfig>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "config", "campaign_v01.json")))!;

    private static Campaign Quiet()
    {
        var config = Config(); config.Rules.MinGarrison = int.MaxValue;
        return new Campaign(config, 1011);
    }

    private static void Advance(Campaign w, int turns)
    {
        for (int i = 0; i < turns; i++) w.AdvanceTurn();
    }

    [Test]
    public void BothKindsOfProjectShareCapacityAndDebitExactlyOnce()
    {
        var w = Quiet();
        var han = w.Nations["Han"];
        decimal opening = han.Silver;
        int palace = w.QuoteProject("Han", "Capital", Landmark.Palace).cost;
        int gate = w.QuoteProject("Han", "Gate").cost;
        Assert.That(w.StartProject("Han", "Capital", Landmark.Palace), Is.True);
        Assert.That(w.StartProject("Han", "Capital", Landmark.Palace), Is.False);
        Assert.That(w.StartProject("Han", "Gate"), Is.True);
        Assert.That(w.QuoteProject("Han", "Capital", Landmark.Academy).reason, Is.EqualTo("全国工程已满"));
        Assert.That(w.StartProject("Han", "Capital", Landmark.Academy), Is.False);
        Assert.That(han.ActiveProjects, Has.Count.EqualTo(2));
        Assert.That(han.Silver, Is.EqualTo(opening - palace - gate));
        Assert.That(w.Ledger.Sum(e=>e.Silver), Is.EqualTo(han.Silver - opening));
    }

    [TestCase("Wei", "Farm")]
    [TestCase("Zhao", "Market")]
    public void RevenueChangesOnCompletionMonthAndStopsAtLevelThree(string nation, string site)
    {
        var w = Quiet();
        var city = w.Cities[site];
        for (int level=2; level<=3; level++)
        {
            int duration = w.QuoteProject(nation, site).months;
            Assert.That(w.StartProject(nation, site), Is.True);
            Advance(w, duration*3-1);
            Assert.That(city.UpgradeMonthsLeft, Is.EqualTo(1));
            Assert.That(city.CityLevel, Is.EqualTo(level-1));
            var priorIncome = w.CityIncome(city);
            Advance(w, 1);
            var row = w.Ledger.Last(e=>e.Reason=="产出/"+site);
            var factor = (1+w.Effect(city.Site.Type,level))/(1+w.Effect(city.Site.Type,level-1));
            Assert.That(site=="Farm"?row.Grain:row.Silver, Is.EqualTo((site=="Farm"?priorIncome.grain:priorIncome.tax)*factor).Within(0.02));
            Assert.That(city.CityLevel, Is.EqualTo(level));
            Assert.That(city.UpgradeMonthsLeft, Is.Zero);
            Assert.That(w.Nations[nation].ActiveProjects, Is.Empty);
        }
        Assert.That(w.StartProject(nation,site),Is.False);
    }

    [Test]
    public void CaptureCancelsPaidWorkDamagesCityAndBlocksPacificationStart()
    {
        var w = Quiet();
        Assert.That(w.StartProject("Wei","Farm"), Is.True);
        Advance(w,9);
        Assert.That(w.Cities["Farm"].CityLevel,Is.EqualTo(2));
        Assert.That(w.StartProject("Wei","Farm"),Is.True);
        Assert.That(w.March("Han1","Farm"), Is.True);
        Advance(w,3);
        var city=w.Cities["Farm"];
        Assert.That(city.Owner,Is.EqualTo("Han"));
        Assert.That(city.CityLevel,Is.EqualTo(1));
        Assert.That(city.UpgradeMonthsLeft,Is.Zero);
        Assert.That(w.Nations["Wei"].ActiveProjects,Is.Empty);
        var fees = Config().Construction.CityCost;
        Assert.That(w.Ledger.Where(e=>e.Nation=="Wei" && e.Reason.StartsWith("营造/")).Sum(e=>e.Silver),
            Is.EqualTo(-fees.Sum()));
        Assert.That(w.Nations["Wei"].Silver,Is.EqualTo(Config().Nations.Single(n=>n.Id=="Wei").Silver+
            w.Ledger.Where(e=>e.Nation=="Wei").Sum(e=>e.Silver)));
        Assert.That(w.Ledger.Where(e=>e.Nation=="Wei" && e.Silver>0).All(e=>e.Reason.StartsWith("产出/")),Is.True);
        Assert.That(w.QuoteProject("Han","Farm").reason,Is.EqualTo("占领安抚中"));
        Assert.That(w.StartProject("Han","Farm"),Is.False);
    }

    [Test]
    public void PoorTreasuryAndBesiegedSitesCannotStart()
    {
        var cfg=Config();
        cfg.Nations.Single(n=>n.Id=="Han").Silver=0;
        var w=new Campaign(cfg,1011);
        Assert.That(w.QuoteProject("Han","Gate").reason,Is.EqualTo("国库不足"));
        Assert.That(w.StartProject("Han","Gate"),Is.False);
        Assert.That(w.March("Wei2","Gate"),Is.True);
        Assert.That(w.QuoteProject("Han","Gate").reason,Is.EqualTo("敌军围攻"));
        Assert.That(w.StartProject("Han","Gate"),Is.False);
        Assert.That(w.Ledger,Is.Empty);
    }

    [Test]
    public void ImperialRoadChangesOnlyDomesticMarchAndGateGetsActualHitPoints()
    {
        var cfg=Config();
        cfg.Rules.MinGarrison=int.MaxValue;
        cfg.RoadDurations["Capital/Gate"]=10;
        var w=new Campaign(cfg,1011);
        Assert.That(w.StartProject("Han","Capital",Landmark.ImperialRoad),Is.True);
        Assert.That(w.StartProject("Han","Gate"),Is.True);
        Advance(w,9);
        Assert.That(w.GateHp(w.Cities["Gate"]),Is.EqualTo(1000));
        Assert.That(w.IsImperialRoad("Han","Gate","Farm"),Is.False);
        Assert.That(w.TravelTurns("Han","Gate","Farm"),Is.EqualTo(cfg.Rules.RoadTurns));
        Assert.That(w.March("Han1","Capital"),Is.True);
        Assert.That(w.Armies["Han1"].Remaining,Is.EqualTo(9));
    }

    [Test]
    public void PalaceAndAcademyChangePostedStabilityAndActualGuidedGrowth()
    {
        var control=Quiet();
        var w=Quiet();
        Assert.That(w.StartProject("Han","Capital",Landmark.Palace),Is.True);
        Assert.That(w.StartProject("Han","Capital",Landmark.Academy),Is.True);
        Assert.That(w.GuideYouth(true) && control.GuideYouth(true),Is.True);
        Advance(w,36);
        Advance(control,36);
        Assert.That(w.YouthSkill-control.YouthSkill,Is.EqualTo(Config().Academy.MonthlySkill*0.05m*10));
        Assert.That(w.Nations["Han"].Stability-control.Nations["Han"].Stability,Is.EqualTo(2));
    }

    [Test]
    public void DrillGroundReturnsExistingWoundedToHomeArmyEarlier()
    {
        var w=Quiet();
        var control=Quiet();
        Assert.That(w.StartProject("Han","Capital",Landmark.DrillGround),Is.True);
        foreach(var campaign in new[]{w,control})
        {
            Advance(campaign,9);
            Assert.That(campaign.ApplyEncounter("skirmish","Han1","Wei1"),Is.True);
            Advance(campaign,(Config().Rules.HeavyRecoveryMonths-1)*3);
            campaign.Audit();
        }
        Assert.That(w.Injuries.Where(i=>i.Army=="Han1").Sum(i=>i.Count),
            Is.LessThan(control.Injuries.Where(i=>i.Army=="Han1").Sum(i=>i.Count)));
    }

    [Test]
    public void FortAcceleratesStationedTrainingAndPassDelaysBreach()
    {
        var w=Quiet();
        var control=Quiet();
        Assert.That(w.StartProject("Wei","Fort"),Is.True);
        Assert.That(w.StartProject("Han","Gate"),Is.True);
        foreach(var campaign in new[]{w,control})
        {
            Advance(campaign,9);
            Assert.That(campaign.March("Wei2","Gate"),Is.True);
            Advance(campaign,4);
        }
        Assert.That(w.Armies["Wei1"].Training,Is.GreaterThan(control.Armies["Wei1"].Training));
        Assert.That(w.GateHp(w.Cities["Gate"]),Is.EqualTo(200));
        Assert.That(w.Armies["Wei2"].To,Is.EqualTo("Gate"));
        Assert.That(control.Armies["Wei2"].To,Is.Empty);
    }

    [Test]
    public void PolicyLocksForYearAndPostingIsUnique()
    {
        var w = Quiet();
        Assert.That(w.SelectPolicy("Han", "Rest"), Is.True);
        Assert.That(w.SelectPolicy("Han", "Trade"), Is.False);
        Assert.That(w.Appoint("Han", "Premier", "Premier"), Is.True);
        Assert.That(w.Appoint("Han", "Treasury", "Premier"), Is.False);
        Advance(w, 35);
        Assert.That(w.SelectPolicy("Han", "Arms"), Is.False);
        Advance(w, 1);
        Assert.That(w.SelectPolicy("Han", "Arms"), Is.True);
    }

    [Test]
    public void EachPostChangesRealMonthlyAccounts()
    {
        foreach (string post in Config().Officers.Keys)
        {
            var baseline = Quiet(); var appointed = Quiet();
            appointed.Appoint("Han", post, post);
            baseline.SetTraining("Han", true); appointed.SetTraining("Han", true);
            Advance(baseline, 3); Advance(appointed, 3);
            Assert.That(post switch
            {
                "Premier" or "Treasury" => appointed.Nations["Han"].Silver > baseline.Nations["Han"].Silver,
                "Education" => appointed.Nations["Han"].Learning > baseline.Nations["Han"].Learning &&
                             appointed.Nations["Han"].Silver > baseline.Nations["Han"].Silver,
                "Military" => appointed.Armies["Han1"].Training > baseline.Armies["Han1"].Training,
                _ => appointed.Nations["Han"].Grain > baseline.Nations["Han"].Grain
            }, Is.True, post);
        }
    }

    [Test]
    public void RecruitmentAndRecoveryMoveExistingPeopleExactlyOnce()
    {
        var w = Quiet(); long population = w.Population;
        var city = w.Cities["Gate"]; int before = city.People;
        Assert.That(w.Recruit("Han1", 100), Is.EqualTo(100));
        Assert.That(city.People, Is.EqualTo(before - 100));
        Assert.That(w.Recruit("Han1", 100), Is.Zero);
        Assert.That(w.Demobilize("Han1", 100), Is.EqualTo(100));
        Assert.That(w.Population, Is.EqualTo(population));
        Assert.That(w.ApplyEncounter("one", "Han1", "Wei1"), Is.True);
        int soldiers = w.Armies["Han1"].Soldiers;
        Assert.That(w.ApplyEncounter("one", "Han1", "Wei1"), Is.False);
        Assert.That(w.Population + w.Dead, Is.EqualTo(population));
        Assert.That(w.Injuries, Is.Not.Empty);
        Advance(w, 18);
        Assert.That(w.Injuries, Is.Empty);
        Assert.That(w.Armies["Han1"].Soldiers, Is.GreaterThan(soldiers));
        Assert.That(w.Population, Is.EqualTo(population + w.Births - w.Dead));
    }

    [Test]
    public void MutualPeaceStopsMarchingAndCannotChargeTwice()
    {
        var w = Quiet();
        Assert.That(w.March("Han1", "Farm"), Is.True);
        Assert.That(w.OfferPeace("Han", "Wei", 1), Is.False);
        decimal silver = w.Nations["Han"].Silver + w.Nations["Wei"].Silver;
        Assert.That(w.OfferPeace("Han", "Wei", w.PeaceQuote("Han","Wei")), Is.True);
        Assert.That(w.Armies["Han1"].To, Is.Empty);
        Assert.That(w.OfferPeace("Wei", "Han", 130), Is.False);
        Assert.That(w.Nations["Han"].Silver + w.Nations["Wei"].Silver, Is.EqualTo(silver));
        Assert.That(w.March("Han1", "Farm"), Is.False);
        Advance(w, 18);
        Assert.That(w.March("Han1", "Farm"), Is.True);
    }

    [Test]
    public void OccupationKeepsResidentsAndRestoresYield()
    {
        var w = Quiet(); w.March("Han1", "Farm");
        Advance(w, 3);
        Assert.That(w.Cities["Farm"].Owner, Is.EqualTo("Han"));
        var first = w.Ledger.Single(e => e.Nation == "Han" && e.Reason == "产出/Farm").Grain;
        Assert.That(w.Cities["Farm"].PacifyLeft, Is.EqualTo(3));
        Advance(w, 12);
        Assert.That(w.Cities["Farm"].PacifyLeft, Is.Zero);
        Assert.That(w.Ledger.Last(e => e.Reason == "产出/Farm").Grain, Is.GreaterThan(first));
    }

    [Test]
    public void RoadInterceptionAndNpcReliefUseActualSquads()
    {
        var w = Quiet(); w.March("Han1", "Farm"); w.March("Wei2", "Gate");
        Advance(w, 2); Assert.That(w.Events.Any(e => e.Contains(" intercept ")), Is.True);
        var live = new Campaign(Config(), 1011);
        live.March("Han1", "Farm"); Advance(live, 1);
        Assert.That(live.Events, Does.Contain("0 march Wei1 Fort Farm"));
    }

    [Test]
    public void ScarcityReducesStabilityAndCancelsOptionalSpending()
    {
        var cfg = Config();
        cfg.Rules.MinGarrison = int.MaxValue;
        cfg.Rules.Pay = 100;
        cfg.Rules.Rations = 100;
        var w = new Campaign(cfg, 1011);
        w.SetTraining("Han", true);
        Advance(w, 3);
        Assert.That(w.Nations["Han"].Silver, Is.Zero);
        Assert.That(w.Nations["Han"].Grain, Is.Zero);
        Assert.That(w.Nations["Han"].Stability, Is.LessThan(cfg.Nations[0].Stability));
        Assert.That(w.Ledger.Any(e => e.Nation == "Han" && e.Reason.StartsWith("训练")), Is.False);
        Assert.That(w.Events.Any(e => e.Contains("shortage Han")), Is.True);
    }

    [TestCase("Balanced")]
    [TestCase("Arms")]
    [TestCase("Trade")]
    [TestCase("Talent")]
    [TestCase("Rest")]
    public void PolicyAppliesConfiguredBenefitAndCost(string id)
    {
        var w = Quiet();
        var baseWorld = Quiet();
        w.SetTraining("Han", true); baseWorld.SetTraining("Han", true);
        w.SelectPolicy("Han", id);
        Advance(w, 3); Advance(baseWorld, 3);
        var actual = w.Nations["Han"]; var baseline = baseWorld.Nations["Han"];
        decimal TrainingCharge(Campaign world) => -world.Ledger.Where(e => e.Nation == "Han" && e.Reason.StartsWith("训练")).Sum(e => e.Silver);
        Assert.That(id switch
        {
            "Rest" => actual.Grain > baseline.Grain && w.Recruit("Han1", 1000) < baseWorld.Recruit("Han1", 1000),
            "Trade" => actual.Silver > baseline.Silver && w.Recruit("Han1", 1000) < baseWorld.Recruit("Han1", 1000),
            "Arms" => TrainingCharge(w) > TrainingCharge(baseWorld) && w.Armies["Han1"].Training > baseWorld.Armies["Han1"].Training,
            "Talent" => actual.Silver < baseline.Silver && actual.Learning > baseline.Learning,
            _ => actual.Silver == baseline.Silver && actual.Grain == baseline.Grain
        }, Is.True);
    }

    [Test]
    public void TreatyHasExposedWindowAndDynamicPrice()
    {
        var w=Quiet();
        var first=w.PeaceQuote("Han","Wei");
        w.Demobilize("Han1",500);
        Assert.That(w.PeaceQuote("Han","Wei"),Is.GreaterThan(first));
        Assert.That(w.OfferPeace("Han","Wei",w.PeaceQuote("Han","Wei")),Is.True);
        Advance(w,18);
        Assert.That(w.AtPeace("Han","Wei"),Is.False);
        Assert.That(w.OfferPeace("Wei","Han",1000),Is.False);
        Advance(w,36);
        Assert.That(w.PeaceWait("Wei","Han"),Is.Zero);
    }

    [Test]
    public void MentorNeedsEligibleVeteranAndSixFundedMonths()
    {
        var world=Quiet();
        Assert.That(world.YouthHired,Is.True);
        Assert.That(world.HireYouth(),Is.False);
        Assert.That(world.GuideYouth(true),Is.True);
        Advance(world,15);
        Assert.That(world.HasInheritedOrder,Is.False);
        Advance(world,3);
        Assert.That(world.HasInheritedOrder,Is.True);
        Assert.That(world.YouthSkill,Is.GreaterThan(Config().Academy.PupilSkill));
        var cfg=Config();cfg.Academy.VeteranAge=40;
        var young=new Campaign(cfg,1011);young.HireYouth();
        Assert.That(young.GuideYouth(true),Is.False);
    }

    [Test]
    public void OpeningGeniusBoostsPostedTaxAndRealRecruitment()
    {
        var baseline=Quiet(); var court=Quiet();
        Assert.That(court.Appoint("Han","Premier","Premier"),Is.True);
        Assert.That(court.Recruit("Han1",1000),Is.GreaterThan(baseline.Recruit("Han1",1000)*1.4m));
        Advance(baseline,9); Advance(court,9);
        decimal taxes(Campaign w)=>w.Ledger.Where(e=>e.Nation=="Han" && e.Reason.StartsWith("产出/")).Sum(e=>e.Silver);
        Assert.That(taxes(court),Is.GreaterThan(taxes(baseline)*1.4m));
        Assert.That(court.YouthSkill,Is.LessThan(Config().Academy.Potential));
    }

    [Test]
    public void LosingCapitalRemovesGeniusAndAppointmentBenefits()
    {
        var w=Quiet();
        w.Appoint("Han","Premier","Premier");
        int empowered=w.MonthlyLevyLimit("Han");
        Assert.That(w.March("Zhao1","Capital"),Is.True);
        Advance(w,3);
        Assert.That(w.YouthCaptured,Is.True);
        Assert.That(w.OfficeHolder("Han","Premier"),Is.Empty);
        Assert.That(w.MonthlyLevyLimit("Han"),Is.LessThan(empowered));
        Assert.That(w.Appoint("Han","Premier","Premier"),Is.False);
        Assert.That(w.HireYouth(),Is.False);
    }

    [TestCase(10)]
    [TestCase(20)]
    public void LongRunReplaysAndEveryMonthlyBalanceReconciles(int years)
    {
        var cfg = Config(); var a = new Campaign(cfg, 1011); var b = new Campaign(Config(), 1011);
        for (int month = 0; month < years * 12; month++)
        {
            var start = a.Nations.Values.ToDictionary(n => n.Id, n => (n.Silver, n.Grain, n.Stability));
            int offset = a.Ledger.Count;
            Advance(a, 3); Advance(b, 3);
            foreach (var n in a.Nations.Values)
            {
                var entries = a.Ledger.Skip(offset).Where(e => e.Nation == n.Id).ToArray();
                Assert.That(n.Silver, Is.EqualTo(start[n.Id].Silver + entries.Sum(e => e.Silver)));
                Assert.That(n.Grain, Is.EqualTo(start[n.Id].Grain + entries.Sum(e => e.Grain)));
                Assert.That(n.Stability, Is.EqualTo(start[n.Id].Stability + entries.Sum(e => e.Stability)));
            }
        }
        Assert.That(JsonConvert.SerializeObject(a), Is.EqualTo(JsonConvert.SerializeObject(b)));
        Assert.That(a.Events.Any(e => e.Contains(" march Wei")), Is.True);
        Assert.That(a.Cities["Market"].Owner,Is.EqualTo("Zhao"));
    }
}
