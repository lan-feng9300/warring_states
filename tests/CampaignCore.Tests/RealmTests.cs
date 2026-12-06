using Newtonsoft.Json;
using NUnit.Framework;

namespace WarringStates.CampaignCore.Tests;

public class RealmTests
{
    private static CampaignConfig Load(){
        string Read(string name)=>File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"config",name+".json"));
        var config=JsonConvert.DeserializeObject<CampaignConfig>(Read("campaign_v01"))!;
        JsonConvert.DeserializeObject<RealmScenario>(Read("realms17"))!.Apply(config);
        return config;
    }
    [Test]
    public void SeventeenNationsShareExactlyThirtyFourCitiesAndTenWeakerArmies(){
        var cfg=Load();var w=new Campaign(cfg,1011);
        Assert.That(w.ActiveNations.Count(),Is.EqualTo(17));
        Assert.That(w.Cities.Count,Is.EqualTo(34));
        Assert.That(cfg.Nations.Select(n=>cfg.Cities.Count(c=>c.Owner==n.Id)),
            Is.EqualTo(new[]{4,4,3,3,3,3,3,2,1,1,1,1,1,1,1,1,1}));
        foreach(var n in cfg.Nations.Skip(7)){
            var army=w.Armies.Values.Single(a=>a.Nation==n.Id);
            Assert.That(army.Soldiers,Is.LessThan(1000));
        }
        Assert.That(w.Armies["Yiqu1"].Training,Is.GreaterThan(w.Armies["Zheng1"].Training));
    }

    [Test]
    public void AllStartingCountriesControlTheirOwnSeatArmiesAndTreasury(){
        foreach(var start in Load().Nations){
            var cfg=Load();var w=new Campaign(cfg,1011,start.Id);
            Assert.That(w.Cities[start.Base].Owner,Is.EqualTo(w.PlayerNation));
            Assert.That(w.Appoint(start.Id,"Premier","Premier"),Is.True);
            var before=w.Nations[start.Id].Silver;
            var fee=w.QuoteProject(start.Id,start.Base,Landmark.Palace).cost;
            Assert.That(w.StartProject(start.Id,start.Base,Landmark.Palace),Is.True,start.Id);
            Assert.That(w.Nations[start.Id].Silver,Is.EqualTo(before-fee));
            w.AdvanceTurn();
            Assert.That(w.Armies.Values.Where(a=>a.Nation==start.Id).All(a=>a.To==""),Is.True);
        }
    }

    [Test]
    public void DispatchTraversesOwnedTerritoryBeforeCrossingBorder(){
        var cfg=Load();cfg.Rules.MinGarrison=int.MaxValue;var w=new Campaign(cfg,17);
        Assert.That(w.Dispatch("Han1","函谷"),Is.True);
        Assert.That(w.Armies["Han1"].To,Is.EqualTo("宜阳"));
        for(int i=0;i<cfg.Rules.RoadTurns+1;i++)w.AdvanceTurn();
        Assert.That(w.Armies["Han1"].To,Is.EqualTo("函谷"));
    }

    [Test]
    public void RoadGraphMatchesOrdersAndIsSymmetricAndConnected(){
        var cfg=Load();
        var graph=cfg.Cities.ToDictionary(c=>c.Id,c=>new HashSet<string>());
        foreach(var road in cfg.Roads){
            Assert.That(graph[road[0]].Add(road[1]) && graph[road[1]].Add(road[0]),Is.True);
        }
        // Every pair is specified once in this independent reference.
        string[] reference={
            "义渠 雍城 晋阳","雍城 咸阳 汉中","咸阳 函谷 汉中","函谷 安邑 洛邑 宜阳 南阳",
            "汉中 成都 江州 南阳","成都 江州","江州 郢都","代郡 晋阳 灵寿 易水","晋阳 灵寿 邯郸 上党",
            "灵寿 邯郸 易水 蓟城","易水 蓟城","蓟城 辽东","邯郸 上党 河内 濮阳 临淄","上党 安邑 河内",
            "安邑 河内 洛邑","河内 濮阳 洛邑 大梁","洛邑 宜阳 阳翟","宜阳 阳翟 南阳","阳翟 新郑 南阳",
            "新郑 大梁 睢阳 南阳","大梁 濮阳 睢阳","濮阳 睢阳 临淄 泰安","睢阳 曲阜 寿春 南阳",
            "临淄 泰安 即墨","即墨 泰安 曲阜","泰安 曲阜","曲阜 寿春 姑苏","南阳 郢都 寿春",
            "郢都 寿春 丹阳","寿春 丹阳 姑苏","丹阳 姑苏 会稽","姑苏 会稽"};
        int count=0;
        foreach(var row in reference){
            var ids=row.Split(' ');
            foreach(var other in ids.Skip(1)){
                Assert.That(graph[ids[0]].Contains(other) && graph[other].Contains(ids[0]),Is.True);count++;
            }
        }
        Assert.That(cfg.Roads.Length,Is.EqualTo(count));
        var reached=new HashSet<string>{"阳翟"};var queue=new Queue<string>(reached);
        while(queue.Count>0)foreach(var next in graph[queue.Dequeue()])if(reached.Add(next))queue.Enqueue(next);
        Assert.That(reached.Count,Is.EqualTo(34));
    }

    [Test]
    public void MapVerticesAndCityHitTargetsAreInBounds(){
        foreach(var city in Load().Cities){
            var polygon=city.Polygon;bool inside=false;
            Assert.That(polygon.Length,Is.GreaterThanOrEqualTo(3));
            for(int i=0;i<polygon.Length;i++){
                var a=polygon[i];var b=polygon[(i+1)%polygon.Length];
                Assert.That(a[0],Is.InRange(0,1392));Assert.That(a[1],Is.InRange(0,565));
                if((a[1]>city.Y)!=(b[1]>city.Y) && city.X<(b[0]-a[0])*(city.Y-a[1])/(b[1]-a[1])+a[0])inside=!inside;
            }
            Assert.That(inside,Is.True,city.Id);
            var tris=city.Triangles;
            Assert.That(tris.Length,Is.EqualTo(3*(polygon.Length-2)));
            double actual=0,expected=0;
            for(int i=0;i<tris.Length;i+=3){
                var a=polygon[tris[i]];var b=polygon[tris[i+1]];var c=polygon[tris[i+2]];
                double cross=(b[0]-a[0])*(c[1]-a[1])-(b[1]-a[1])*(c[0]-a[0]);
                Assert.That(cross,Is.Positive,city.Id);actual+=cross;
            }
            for(int i=0;i<polygon.Length;i++){
                var a=polygon[i];var b=polygon[(i+1)%polygon.Length];
                expected+=(double)a[0]*b[1]-(double)b[0]*a[1];
            }
            Assert.That(actual,Is.EqualTo(expected).Within(.1),city.Id);
        }
    }
    [Test]
    public void AnnexationTransfersCitiesRetiresOnlyLandlessStatesAndConservesPeople(){
        var w=new Campaign(Load(),1011);long before=w.Population;
        Assert.That(w.SimulateAnnexation("Han","新郑"),Is.True);
        Assert.That(w.SimulateAnnexation("Han","姑苏"),Is.True);
        Assert.That(w.Nations["Yue"].IsEliminated,Is.False);
        Assert.That(w.ForeignCandidates("Han"),Does.Contain("Yue"));
        Assert.That(w.SimulateAnnexation("Han","会稽"),Is.True);
        Assert.That(w.SimulateAnnexation("Han","会稽"),Is.False);
        foreach(string site in new[]{"新郑","姑苏","会稽"})Assert.That(w.Cities[site].Owner,Is.EqualTo("Han"));
        foreach(string id in new[]{"Zheng","Yue"}){
            Assert.That(w.Nations[id].IsEliminated,Is.True);
            Assert.That(w.ForeignCandidates("Han"),Does.Not.Contain(id));
            Assert.That(w.OfferPeace("Han",id,1000),Is.False);
        }
        Assert.That(w.ActiveNations.Count(),Is.EqualTo(15));Assert.That(w.Eliminations.Count,Is.EqualTo(2));
        Assert.That(w.Population,Is.EqualTo(before));
        for(int i=0;i<54;i++)w.AdvanceTurn();
        Assert.That(w.Armies.Values.Where(a=>w.Nations[a.Nation].IsEliminated).All(a=>a.Soldiers==0),Is.True);
        w.Audit();
    }
    [Test]
    public void MarchingIntoXinzhengUsesSameEliminationRule(){
        var cfg=Load();cfg.Rules.MinGarrison=int.MaxValue;var w=new Campaign(cfg,3);
        Assert.That(w.Dispatch("Han1","新郑"),Is.True);
        for(int i=0;i<cfg.Rules.RoadTurns;i++)w.AdvanceTurn();
        Assert.That(w.Cities["新郑"].Owner,Is.EqualTo("Han"));
        Assert.That(w.Nations["Zheng"].IsEliminated,Is.True);w.Audit();
    }
}
