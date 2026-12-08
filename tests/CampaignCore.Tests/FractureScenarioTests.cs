using Newtonsoft.Json;
using NUnit.Framework;

namespace WarringStates.CampaignCore.Tests;

public class FractureScenarioTests
{
    private static CampaignConfig Config(){
        string FileText(string id)=>File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"config",id+".json"));
        var cfg=JsonConvert.DeserializeObject<CampaignConfig>(FileText("campaign_v01"))!;
        JsonConvert.DeserializeObject<RealmScenario>(FileText("realms29"))!.Apply(cfg);
        return cfg;
    }

    [Test]
    public void StarsUseUnroundedSkillAndPotentialAndGrowthMatchesThePosting(){
        Assert.That(new[]{19.99m,20,39.99m,40,51.99m,52,64.99m,65,79.99m,80,91.99m,92,100}
            .Select(General.Stars),Is.EqualTo(new[]{1,2,2,3,3,4,4,5,5,6,6,7,7}));
        var w=new Campaign(Config(),1011);
        var g=w.FindGeneral("Han/Commander")!;
        Assert.That(w.BreakthroughPreview(g),Does.Contain("还差 10"));
        Assert.That(General.NextStar(91.99m),Is.EqualTo(92));
        Assert.That(General.NextStar(92),Is.Null);
        var deeds=new CommanderDeeds{Rating=9.14m,Impact=10,SpecialtyHighlights=11};
        Assert.That(w.GrowthParts(g,deeds),Is.EqualTo((0.73m,0.5m)));
        deeds.SpecialtyHighlights=0;
        Assert.That(w.GrowthParts(g,deeds),Is.EqualTo((0.73m,0m)));
        deeds.Impact=0;
        Assert.That(w.GrowthParts(g,deeds),Is.EqualTo((0m,0m)));
    }

    [Test]
    public void LegacyFieldResultWithoutDeedsDoesNotInventCareerMilestones(){
        var w=new Campaign(Config(),1011);
        w.Dispatch("Han1","新郑");
        int resolved=0;
        for(int i=0;i<3 && resolved==0;i++)w.AdvanceTurn((a,b,kind)=>{
            resolved++;
            return JsonConvert.DeserializeObject<CampaignFieldResult>(JsonConvert.SerializeObject(new{
                WinnerId=a.Id,Attacker=new{Initial=a.Soldiers,Returned=a.Soldiers},Defender=new{Initial=b.Soldiers,Returned=b.Soldiers}
            }))!;
        });
        Assert.That(resolved,Is.EqualTo(1));
        var g=w.FindGeneral("Han/Commander")!;
        Assert.That((g.Milestones.Count,g.Battles,g.Skill),Is.EqualTo((0,0,70m)));
        w.Audit();
    }

    [Test]
    public void CommandAssignmentReleasesOfficeAndLocksOfficersInTransit(){
        var w=new Campaign(Config(),1013);
        var g=w.FindGeneral("Han/Military")!;
        Assert.That(w.AppointGeneral("Han1",g.Key),Is.True);
        Assert.That(w.OfficeHolder("Han","Military"),Is.Empty);
        Assert.That(w.Appoint("Han","Military","Military"),Is.False);
        Assert.That(w.AppointGeneral("Han2","Han/Commander"),Is.True);
        Assert.That(w.AppointGeneral("Han1","Han/Commander"),Is.True);
        Assert.That(w.GeneralFor(w.Armies["Han2"]),Is.SameAs(g));
        Assert.That(w.Dispatch("Han1","新郑"),Is.True);
        Assert.That(w.AppointGeneral("Han1",g.Key),Is.False);
        Assert.That(w.AppointGeneral("Han2","Han/Commander"),Is.False);
    }

    [TestCase(true,true,false)]
    [TestCase(true,false,false)]
    [TestCase(false,true,false)]
    [TestCase(true,true,true)]
    public void CaptivityUsesGuardOutcomeAndPaidSettlementOnlyOnce(bool win,bool captured,bool commission){
        var cfg=Config();
        if(commission)cfg.FieldCourt.FallenNationBonus=0;
        var w=new Campaign(cfg,1011);
        var our=w.GeneralFor(w.Armies["Han1"])!;
        var enemy=w.GeneralFor(w.Armies["Zheng1"])!;
        var loser=win?enemy:our;
        Assert.That(w.Dispatch("Han1","新郑"),Is.True);
        int encounters=0;
        for(int i=0;i<3 && encounters==0;i++)w.AdvanceTurn((a,b,kind)=>{
            encounters++;
            FieldLosses Loss(Army army){
                bool lost=army.Nation==(win?"Zheng":"Han");
                return new FieldLosses{Initial=army.Soldiers,Returned=army.Soldiers-(lost?1:0),Captured=lost?1:0};
            }
            CommanderDeeds Deeds(Army army)=>new CommanderDeeds{Rating=8,Impact=15,SpecialtyHighlights=1,
                Captured=captured && army.Nation==(win?"Zheng":"Han")};
            return new CampaignFieldResult{WinnerId=win?"Han1":"Zheng1",Attacker=Loss(a),Defender=Loss(b),
                AttackerDeeds=Deeds(a),DefenderDeeds=Deeds(b)};
        });
        Assert.That(encounters,Is.EqualTo(1));
        Assert.That(our.Battles,Is.EqualTo(1));
        Assert.That(enemy.Battles,Is.EqualTo(1));
        Assert.That(w.FieldGrowth(our,new CommanderDeeds{Rating=9}),Is.Zero);
        Assert.That(w.FieldGrowth(our,new CommanderDeeds{Rating=8,Impact=1,SpecialtyHighlights=1}),
            Is.GreaterThan(w.FieldGrowth(our,new CommanderDeeds{Rating=8,Impact=1})));
        var silver=w.Nations["Han"].Silver;
        var price=w.OfferPrice(loser,win);
        if(win && captured){
            Assert.That(w.Willingness(loser,false,false),Is.LessThan(w.RequiredWillingness));
            Assert.That(w.NegotiateGeneral(loser.Key),Is.False);
            Assert.That(w.Nations["Han"].Silver,Is.EqualTo(silver));
        }
        Assert.That(w.NegotiateGeneral(loser.Key,win,commission),Is.EqualTo(captured));
        Assert.That(w.Nations["Han"].Silver,Is.EqualTo(silver-(captured?price:0)));
        Assert.That(w.NegotiateGeneral(loser.Key),Is.False);
        if(captured){
            Assert.That(loser.Nation,Is.EqualTo("Han"));
            Assert.That(w.Armies.Values.Count(a=>a.CommanderKey==loser.Key),Is.EqualTo(commission?1:0));
            if(!commission)Assert.That(w.AppointGeneral("Han1",loser.Key),Is.True);
            Assert.That(w.GeneralFor(w.Armies["Han1"]),Is.SameAs(loser));
        }
        w.Audit();
    }

    [Test]
    public void CommanderGrowthStopsAtPotentialAndUnaffordableOfferHasNoSideEffects(){
        var cfg=Config();cfg.FieldCourt.SigningBase=100000;cfg.FieldCourt.VeteranHeadroom=1;
        var w=new Campaign(cfg,1011);var g=w.FindGeneral("Zheng/Commander")!;
        w.Dispatch("Han1","新郑");
        for(int i=0;i<3 && g.Battles==0;i++)w.AdvanceTurn((a,b,kind)=>new CampaignFieldResult{
            WinnerId=a.Id,Attacker=new FieldLosses{Initial=a.Soldiers,Returned=a.Soldiers},
            Defender=new FieldLosses{Initial=b.Soldiers,Captured=b.Soldiers},
            DefenderDeeds=new CommanderDeeds{Impact=50,Rating=10,SpecialtyHighlights=10,Captured=true}});
        Assert.That(g.Skill,Is.EqualTo(g.Potential));
        Assert.That(w.FieldGrowth(g,new CommanderDeeds{Rating=10,Impact=90}),Is.Zero);
        var silver=w.Nations["Han"].Silver;
        Assert.That(w.NegotiateGeneral(g.Key,true),Is.False);
        Assert.That(g.HeldBy,Is.EqualTo("Han"));
        Assert.That(w.Nations["Han"].Silver,Is.EqualTo(silver));
        Assert.That(w.ReleaseGeneral(g.Key),Is.True);
        Assert.That(w.ReleaseGeneral(g.Key),Is.False);
        Assert.That(g.Nation,Is.EqualTo("Zheng"));
    }

    [Test]
    public void EveryPlayableCountryStartsWithNamedStaffAlreadyAtWork(){
        var cfg=Config();
        foreach(var start in cfg.Nations){
            var w=new Campaign(cfg,1011,start.Id);
            Assert.That(start.Roster.Length,Is.EqualTo(6),start.Id);
            Assert.That(start.Roster.Select(p=>p.Name).Distinct().Count(),Is.EqualTo(6));
            Assert.That(start.Roster.All(p=>p.Name.Length>0 && p.Stars>=3 && p.Stars<=7),Is.True);
            Assert.That(w.Nations[start.Id].Silver,Is.EqualTo(start.Silver));
            Assert.That(w.Armies[start.Id+"1"].Commander,Is.EqualTo(start.Roster.Single(p=>p.Id=="Commander").Name));
            foreach(var role in new[]{"Agriculture","Treasury","Military","Education"}){
                Assert.That(w.OfficeHolder(start.Id,role),Is.EqualTo(role));
                Assert.That(w.OfficerSkill(start.Id,role),Is.EqualTo(start.Roster.Single(p=>p.Id==role).Skill));
            }
            var revenue=w.CityIncome(w.Cities[start.Base]).tax;
            Assert.That(w.Vacate(start.Id,"Treasury"),Is.True);
            Assert.That(w.CityIncome(w.Cities[start.Base]).tax,Is.LessThan(revenue));
            var levy=w.MonthlyLevyLimit(start.Id);
            w.Vacate(start.Id,"Military");
            Assert.That(w.MonthlyLevyLimit(start.Id),Is.LessThan(levy));
            Assert.That(w.Academy.Stars,Is.EqualTo(start.Roster[0].Stars));
            Assert.That(w.ProjectedSkill(6,false),Is.GreaterThan(w.YouthSkill));
            if(start.Id=="Han")Assert.That(w.Academy.Stars,Is.EqualTo(7));
            for(int i=0;i<3;i++)w.AdvanceTurn();
            Assert.That(w.Academy.Stars,Is.EqualTo(start.Roster[0].Stars));
            w.Audit();
        }
    }

    [Test]
    public void HanZhaoRetainsSevenStarsWhenHisActualSkillGrows(){
        var cfg=Config();
        var world=new Campaign(cfg,1011);
        var start=world.YouthSkill;
        for(int i=0;i<3;i++)world.AdvanceTurn();
        Assert.That(world.YouthSkill,Is.GreaterThan(start));
        Assert.That(world.Academy.Stars,Is.EqualTo(7));
        Assert.That(world.Academy.Potential,Is.EqualTo(98));
    }

    [Test]
    public void EveryOpeningHasAValidCapitalAndTheSpecifiedForces(){
        var cfg=Config();
        Assert.That(cfg.Cities.Length,Is.EqualTo(36));
        Assert.That(cfg.Nations.Length,Is.EqualTo(29));
        Assert.That(cfg.Nations.Count(n=>n.Tier==NationTier.Major),Is.EqualTo(7));
        foreach(var start in cfg.Nations){
            var w=new Campaign(cfg,1011,start.Id);
            var country=w.Nations[start.Id];bool major=start.Tier==NationTier.Major;
            var seat=w.Cities[country.CapitalCityId];
            Assert.That(seat.Owner,Is.EqualTo(start.Id));
            Assert.That(seat.Site.Type=="Capital",Is.EqualTo(major));
            Assert.That(w.Cities.Values.Count(c=>c.Owner==start.Id),Is.EqualTo(major?2:1));
            Assert.That(w.Armies.Values.Count(a=>a.Nation==start.Id),Is.EqualTo(major?2:1));
            if(!major){
                var army=w.Armies[start.Id+"1"];
                bool veteran=new[]{"Yiqu","Loufan","Zhongshan","Donghu"}.Contains(start.Id);
                Assert.That(army.At,Is.EqualTo(seat.Site.Id));
                Assert.That(army.Training>w.Armies["Zheng1"].Training,Is.EqualTo(veteran));
                Assert.That(army.Soldiers<w.Armies["Zheng1"].Soldiers,Is.EqualTo(veteran));
                Assert.That(w.QuoteProject(start.Id,seat.Site.Id).reason,Is.Empty);
            }
            Assert.That(w.StartProject(start.Id,seat.Site.Id,Landmark.Academy),Is.True);
        }
    }
    [Test]
    public void MinorWaitsForRaidWindowAndOnlyTargetsAnEmptyNeighbour(){
        var cfg=Config();cfg.MinorDoctrine.RaidIntervalTurns=3;
        foreach(var n in cfg.Nations.Where(n=>n.Id!="Xirong"))n.Grain=0;
        var qin=cfg.Nations.First(n=>n.Id=="Qin");qin.Front="函谷";qin.Second=0;
        var w=new Campaign(cfg,11,"Qin");
        for(int i=0;i<2;i++){w.AdvanceTurn();Assert.That(w.Armies["Xirong1"].To,Is.Empty);}
        w.AdvanceTurn();
        Assert.That(w.Armies["Xirong1"].To,Is.EqualTo("咸阳"));
    }

    [Test]
    public void MinorStaysAtCapitalDuringThreatEvenOnRaidTurn(){
        var cfg=Config();cfg.MinorDoctrine.RaidIntervalTurns=1;var w=new Campaign(cfg,11);
        Assert.That(w.Dispatch("Han1","新郑"),Is.True);w.AdvanceTurn();
        Assert.That(w.Armies["Zheng1"].At,Is.EqualTo("新郑"));
        Assert.That(w.Armies["Zheng1"].To,Is.Empty);
    }

    [Test]
    public void CapitalCityAndNationalLandmarkUseSameTwoCrewsAndPostExactlyOnce(){
        var cfg=Config();cfg.Rules.MinGarrison=int.MaxValue;var w=new Campaign(cfg,11);
        var n=w.Nations["Han"];var opening=n.Silver;
        var seat=n.CapitalCityId;
        int a=w.QuoteProject("Han",seat).cost,b=w.QuoteProject("Han",seat,Landmark.ImperialRoad).cost;
        Assert.That(w.StartProject("Han",seat),Is.True);
        Assert.That(w.StartProject("Han",seat,Landmark.ImperialRoad),Is.True);
        Assert.That(w.StartProject("Han",seat,Landmark.Palace),Is.False);
        Assert.That(n.Silver,Is.EqualTo(opening-a-b));
        for(int i=0;i<9;i++)w.AdvanceTurn();
        Assert.That(w.Cities[seat].CityLevel,Is.EqualTo(2));
        Assert.That(n.CapitalLandmarks[Landmark.ImperialRoad],Is.EqualTo(2));
        Assert.That(w.IsImperialRoad("Han",seat,"宜阳"),Is.True);
        Assert.That(n.ActiveProjects,Is.Empty);
    }

    [Test]
    public void TheEightyFourUndirectedRoadsMatchEverySpecifiedNeighbour(){
        var cfg=Config();Assert.That(cfg.Roads.Length,Is.EqualTo(84));
        var neighbours=cfg.Cities.ToDictionary(c=>c.Id,c=>new HashSet<string>());
        foreach(var edge in cfg.Roads){
            Assert.That(edge.Length,Is.EqualTo(2));
            Assert.That(neighbours[edge[0]].Add(edge[1]) && neighbours[edge[1]].Add(edge[0]),Is.True);
        }
        const string reference=@"义渠 陇西 楼烦
陇西 义渠 咸阳 褒中 成都
成都 陇西 褒中 江州
褒中 陇西 成都 咸阳 江州 上庸
江州 成都 褒中 上庸 郢都
上庸 褒中 江州 函谷 南阳 郢都
咸阳 陇西 褒中 楼烦 函谷
函谷 咸阳 上庸 安邑 洛邑 宜阳
楼烦 义渠 咸阳 代郡 晋阳 安邑
代郡 楼烦 晋阳 易水
晋阳 楼烦 代郡 邯郸 灵寿 安邑
邯郸 晋阳 灵寿 安邑 大梁 濮阳
灵寿 晋阳 邯郸 易水 蓟城 大梁 临淄
易水 代郡 灵寿 蓟城
蓟城 灵寿 易水 辽东 临淄
辽东 蓟城
安邑 函谷 楼烦 晋阳 邯郸 洛邑 大梁
大梁 邯郸 灵寿 安邑 洛邑 新郑 濮阳 临淄
洛邑 函谷 安邑 大梁 宜阳 阳翟 新郑
宜阳 函谷 洛邑 阳翟 南阳
阳翟 洛邑 宜阳 新郑 南阳 上蔡
新郑 大梁 洛邑 阳翟 濮阳 睢阳 上蔡
濮阳 邯郸 大梁 新郑 睢阳 临淄 泰安 曲阜
睢阳 新郑 濮阳 曲阜 上蔡 徐州
临淄 灵寿 蓟城 大梁 濮阳 泰安 即墨
泰安 濮阳 临淄 即墨 曲阜 莒城
即墨 临淄 泰安 莒城
曲阜 濮阳 睢阳 泰安 莒城 徐州
莒城 泰安 即墨 曲阜 姑苏 徐州
南阳 上庸 宜阳 阳翟 郢都 上蔡
郢都 江州 上庸 南阳 上蔡 宛丘
上蔡 阳翟 新郑 睢阳 南阳 郢都 徐州 宛丘
徐州 睢阳 曲阜 莒城 上蔡 宛丘 姑苏 会稽
宛丘 郢都 上蔡 徐州 会稽
姑苏 莒城 徐州 会稽
会稽 徐州 宛丘 姑苏";
        foreach(var line in reference.Split('\n')){
            var ids=line.Trim().Split(' ');
            Assert.That(neighbours[ids[0]],Is.EquivalentTo(ids.Skip(1)),ids[0]);
        }
        var visited=new HashSet<string>{"义渠"};var open=new Queue<string>(visited);
        while(open.Count>0)foreach(string next in neighbours[open.Dequeue()])if(visited.Add(next))open.Enqueue(next);
        Assert.That(visited.Count,Is.EqualTo(36));
    }
    private record struct Point(double X,double Y);
    private static double Cross(Point a,Point b,Point p)=>(b.X-a.X)*(p.Y-a.Y)-(b.Y-a.Y)*(p.X-a.X);
    [Test]
    public void PaintedPolygonsTileOneContiguousLandmassWithoutCrossings(){
        var cfg=Config();
        var edges=new Dictionary<(Point,Point),List<string>>();
        foreach(var c in cfg.Cities){
            var points=c.Polygon.Select(p=>new Point(p[0],p[1])).ToArray();
            bool inside=false;var marker=new Point(c.X,c.Y);double polygonArea=0,triangles=0;
            for(int i=0;i<points.Length;i++){
                var a=points[i];var b=points[(i+1)%points.Length];
                Assert.That(a.X,Is.InRange(0,1392));Assert.That(a.Y,Is.InRange(0,565));
                if((a.Y>marker.Y)!=(b.Y>marker.Y) && marker.X<(b.X-a.X)*(marker.Y-a.Y)/(b.Y-a.Y)+a.X)inside=!inside;
                polygonArea+=a.X*b.Y-b.X*a.Y;
                var key=a.X<b.X || a.X==b.X && a.Y<b.Y?(a,b):(b,a);
                if(!edges.TryGetValue(key,out var cells))edges[key]=cells=new List<string>();
                cells.Add(c.Id);
            }
            Assert.That(inside,Is.True,c.Id);
            Assert.That(c.Triangles.Length,Is.EqualTo(3*(points.Length-2)));
            for(int i=0;i<c.Triangles.Length;i+=3){
                double area=Cross(points[c.Triangles[i]],points[c.Triangles[i+1]],points[c.Triangles[i+2]]);
                Assert.That(area,Is.Positive,c.Id);triangles+=area;
            }
            Assert.That(triangles,Is.EqualTo(polygonArea).Within(.01),c.Id);
        }
        Assert.That(edges.Values.All(cities=>cities.Count<=2),Is.True);
        var outer=edges.Where(e=>e.Value.Count==1).Select(e=>e.Key).ToArray();
        var rim=outer.SelectMany(e=>new[]{e.Item1,e.Item2}).Distinct().ToArray();
        Assert.That(rim.All(p=>outer.Count(e=>e.Item1==p || e.Item2==p)==2),Is.True);
        var seen=new HashSet<Point>{rim[0]};var todo=new Queue<Point>(seen);
        while(todo.Count>0){
            var p=todo.Dequeue();
            foreach(var edge in outer.Where(e=>e.Item1==p || e.Item2==p)){
                var next=edge.Item1==p?edge.Item2:edge.Item1;
                if(seen.Add(next))todo.Enqueue(next);
            }
        }
        Assert.That(seen.Count,Is.EqualTo(rim.Length),"Unexpected inland gap or separate island");
        var segments=edges.Keys.ToArray();
        for(int i=0;i<segments.Length;i++)for(int j=i+1;j<segments.Length;j++){
            var (a,b)=segments[i];var (c,d)=segments[j];
            if(Cross(a,b,c)*Cross(a,b,d)<0 && Cross(c,d,a)*Cross(c,d,b)<0)
                Assert.Fail($"Intersecting borders {a}–{b} and {c}–{d}");
        }
    }
    [Test]
    public void EighteenMonthsOfUnaidedAiConsolidateTheOpening(){
        var w=new Campaign(Config(),1011);
        for(int i=0;i<54;i++)w.AdvanceTurn();
        var living=w.ActiveNations.ToArray();
        TestContext.Progress.WriteLine($"18 months: {living.Length} surviving; {living.Count(n=>n.Tier==NationTier.Major)} major; {w.Eliminations.Count} eliminated.");
        Assert.That(living.Length,Is.LessThan(29));
        Assert.That(w.Cities.Values.Select(c=>c.Owner).Distinct(),Is.EquivalentTo(living.Select(n=>n.Id)));
        foreach(var n in living)Assert.That(w.Cities[n.CapitalCityId].Owner,Is.EqualTo(n.Id));
        w.Audit();
    }

    [TestCase("Han1","Han")]
    [TestCase("Zheng1","Zheng")]
    [TestCase("","Zheng")]
    public void FieldReportSettlesOnArrivalOnceAndHonoursTheOutcome(string winner,string owner){
        var w=new Campaign(Config(),1011);
        Assert.That(w.Dispatch("Han1","新郑"),Is.True);
        int calls=0, strength=0;
        for(int i=0;i<3;i++)w.AdvanceTurn((a,b,kind)=>{
            Assert.That((a.Id,b.Id,kind),Is.EqualTo(("Han1","Zheng1","arrival")));
            strength=a.Soldiers;calls++;
            return new CampaignFieldResult{WinnerId=winner,
                Attacker=new FieldLosses{Initial=100,Returned=75,Dead=2,Light=9,Heavy=6,Captured=3,Escaped=5},
                Defender=new FieldLosses{Initial=b.Soldiers,Returned=b.Soldiers-1,Dead=1}};
        });
        Assert.That(calls,Is.EqualTo(1));
        Assert.That(w.Cities["新郑"].Owner,Is.EqualTo(owner));
        Assert.That(w.Armies["Han1"].Soldiers,Is.EqualTo(strength-25));
        Assert.That(w.Injuries.Where(i=>i.Army=="Han1").Sum(i=>i.Count),Is.EqualTo(15));
        Assert.That(w.Armies["Han1"].To,Is.Empty);
        w.Audit();
    }

    [Test]
    public void LastCityEliminatesZhengWhileWeiRelocatesAfterFirstLoss(){
        var w=new Campaign(Config(),1011);long opening=w.Population;
        Assert.That(w.SimulateAnnexation("Han","新郑"),Is.True);
        Assert.That(w.Nations["Zheng"].IsEliminated,Is.True);
        Assert.That(w.SimulateAnnexation("Han","大梁"),Is.True);
        Assert.That(w.Cities["大梁"].Owner,Is.EqualTo("Han"));
        Assert.That(w.Nations["Wei"].CapitalCityId,Is.EqualTo("安邑"));
        Assert.That(w.Nations["Wei"].IsEliminated,Is.False);
        Assert.That(w.Cities["安邑"].Site.Type,Is.EqualTo("Market"));
        Assert.That(w.StartProject("Wei","安邑",Landmark.Palace),Is.True);
        Assert.That(w.SimulateAnnexation("Han","安邑"),Is.True);
        Assert.That(w.Nations["Wei"].CapitalCityId,Is.Empty);
        Assert.That(w.Nations["Wei"].ActiveProjects,Is.Empty);
        Assert.That(w.Nations["Wei"].IsEliminated,Is.True);
        Assert.That(w.ForeignCandidates("Han"),Does.Not.Contain("Wei"));
        Assert.That(w.ActiveNations.Count(),Is.EqualTo(27));
        Assert.That(w.Eliminations.Count,Is.EqualTo(2));
        Assert.That(w.Population,Is.EqualTo(opening));
        for(int i=0;i<54;i++)w.AdvanceTurn();
        w.Audit();
    }
}
