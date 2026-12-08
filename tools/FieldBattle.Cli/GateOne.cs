using Hexi;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;
using WarringStates.BattleCore;
using WarringStates.BattleCore.FieldBattle;
using WarringStates.CampaignCore;

internal static class GateOne
{
    static readonly JsonSerializerSettings Json = new() { Converters = { new StringEnumConverter() } };
    static T Load<T>(string file) => JsonConvert.DeserializeObject<T>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,file+".json")))!;
    static string Encode(object o) => JsonConvert.SerializeObject(o, Json);

    // Freeze both armies at the same arrival callback used by the game.
    static BattleInputSnapshot Xinzheng(FieldRules rules)
    {
        var cfg=Load<CampaignConfig>("campaign_v01");
        Load<RealmScenario>("realms29").Apply(cfg);
        var world=new Campaign(cfg,1011,"Han");
        world.Dispatch("Han1","新郑");
        BattleInputSnapshot? match=null;
        for(int i=0;i<3 && match==null;i++) world.AdvanceTurn((a,b,kind)=>{
            if(a.Id!="Han1" || b.Id!="Zheng1")throw new InvalidDataException("Unexpected contact");
            var data=Load<JObject>("Hexi");
            rules.Units[(int)UnitType.Archer].Range=(decimal)data["ArcherRange"]!;
            ArmyInput Force(Army army,bool player){
                var side=CampaignMatch.Army(data,player);
                new CampaignForce{Commander=army.Commander,Soldiers=army.Soldiers,Energy=army.Energy,Training=army.Training}.Muster(side);
                if(string.IsNullOrEmpty(side.CommanderId))side.CommanderId="郑军主将";
                if(player){
                    side.Shape=ArmyFormation.CraneWing;
                    var cells=data["ShapeDeployments"]![side.Shape.ToString()]!;
                    for(int k=0;k<side.Squads.Length;k++){
                        var s=side.Squads[k];s.Column=(int)cells[k]![0]!;s.Row=(int)cells[k]![1]!;
                        s.Role=s.Row==0 && s.Id!=side.BatteryCrewId?SquadRole.Reserve:SquadRole.Frontline;
                    }
                }
                return side;
            }
            match=new(){BattleId=$"{world.Turn}/{kind}/{a.Id}/{b.Id}",Seed=(uint)(1011+world.Turn),
                RulesVersion=rules.Version,CommandBattle=true,Woodland=data["Woodland"]!.ToObject<CoverPatch[]>()!,
                Player=Force(a,true),Enemy=Force(b,false)};
            return new CampaignFieldResult{WinnerId="",Attacker=new(){Initial=a.Soldiers,Returned=a.Soldiers},Defender=new(){Initial=b.Soldiers,Returned=b.Soldiers}};
        });
        return match??throw new InvalidDataException("No Xinzheng contact");
    }

    static SquadFixture Unit(string id,UnitType type,int n,int col=2,int row=3) => new(){
        Id=id,Unit=type,Soldiers=n,Column=col,Row=row,Energy=85,Training=70,Formation=85,Morale=78};
    static ArmyInput Army(params SquadFixture[] squads) => new(){Squads=squads,CommanderId=squads[0].Id+"将",Shape=ArmyFormation.Arrowhead,Stance=Stance.Assault};
    static ArmyInput Mixed(string side,int n) => Army(Unit(side+"枪",UnitType.Spear,n/4,1),Unit(side+"盾",UnitType.Shield,n/4,3),
        Unit(side+"弓",UnitType.Archer,n/4,2,1),Unit(side+"骑",UnitType.Cavalry,n-3*(n/4),5));

    static BattleInputSnapshot Scenario(string id,FieldRules rules,string mode)
    {
        var b=id=="XZ"?Xinzheng(rules):new BattleInputSnapshot{BattleId=id,RulesVersion=rules.Version,CommandBattle=true,
            Player=Mixed("甲",id=="B01"?2500:1000),Enemy=Mixed("乙",id switch{"B01"=>700,"B03"=>1800,"B04"=>3000,_=>1000})};
        var orders=new List<BattleCommand>();
        void StanceAt(Stance stance,int tick=1,BattleSide side=BattleSide.Player)=>orders.Add(new(){Id=$"{side}/{tick}/{stance}",Type=CommandType.SetStance,Side=side,Stance=stance,Tick=tick});
        switch(id){
            case "B03": b.Enemy=Army(Unit("敌骑",UnitType.Cavalry,1800));b.Player=Army(Unit("枪阵",UnitType.Spear,1000));break;
            case "B04":
                b.Defender=BattleSide.Player;b.DefenseTargetTicks=Load<FixtureConfig>("fixtures_b01_b06").Battles.Single(f=>f.DefenseTargetTicks.HasValue).DefenseTargetTicks!.Value;
                b.Player=Army(Unit("守枪",UnitType.Spear,600),Unit("守弓",UnitType.Archer,400,3,2));
                b.Enemy=Army(Unit("进攻骑兵",UnitType.Cavalry,3000));b.Player.Shape=ArmyFormation.Ring;
                b.Woodland=new[]{new CoverPatch{Left=8,Right=12,Near=22,Far=36,SpeedFactor=.65m,AmbushTicks=8}};break;
            case "B05": b.Player=Army(Unit("枪阵",UnitType.Spear,1000));b.Enemy=Army(Unit("敌骑",UnitType.Cavalry,1000));break;
            case "B06":
                b.Player=Army(Unit("骑队",UnitType.Cavalry,1000,0));b.Enemy=Army(Unit("敌弓",UnitType.Archer,1000,3));
                b.Enemy.Stance=Stance.Steady;b.Enemy.Squads[0].Formation=50;break;
            case "B07": b.Player.Squads.ToList().ForEach(s=>{s.Training=95;s.Energy=10;});
                foreach(var s in b.Enemy.Squads){s.Training=35;s.Energy=100;}break;
            case "B08": b.Enemy.CommanderGuardId=b.Enemy.Squads.Single(s=>s.Unit==UnitType.Shield).Id;StanceAt(Stance.Withdraw,40,BattleSide.Enemy);break;
            case "B09": b.Player=Army(Unit("前列",UnitType.Spear,400),Unit("后列",UnitType.Spear,600,2,2));
                b.Enemy=Army(Unit("敌盾",UnitType.Shield,1000));b.Enemy.Stance=Stance.Steady;
                orders.Add(new(){Id="hold-front",Type=CommandType.Hold,SquadId="前列",Tick=1});break;
        }
        if(mode=="进取" || mode=="失策"){
            bool good=mode=="进取";
            if(id is "B03" or "B04" or "B05")StanceAt(good?Stance.Steady:Stance.Flank);
            else if(id=="B06")StanceAt(good?Stance.Flank:Stance.Steady);
            else if(id=="B07") { StanceAt(Stance.Steady);if(good)StanceAt(Stance.Assault,20);else StanceAt(Stance.Assault,9); }
            else if(good && b.Player.Stance==Stance.Assault){
                var foe=b.Enemy.Squads.FirstOrDefault(s=>s.Unit==UnitType.Archer)??b.Enemy.Squads[0];
                var actor=b.Player.Squads.FirstOrDefault(s=>s.Unit==UnitType.Cavalry)??b.Player.Squads.Last();
                orders.Add(new(){Id="focus",Tick=id=="B09"?13:5,Type=CommandType.Charge,SquadId=actor.Id,TargetSquadId=foe.Id});
            }else StanceAt(good?Stance.Assault:Stance.Steady);
        }
        if(mode=="双AI委托")b.Player.Controller=b.Enemy.Controller=AiTemplate.CentralBreakthrough;
        if(mode=="野战对照"){b.Defender=null;b.DefenseTargetTicks=0;}
        if(mode=="迎骑反击"){
            StanceAt(Stance.Steady);
            StanceAt(Stance.Assault,28);
            orders.Add(new(){Id="disrupt",Tick=36,Type=CommandType.Feint,TargetSquadId=b.Enemy.Squads.Last().Id});
        }
        if(mode=="满精力对照")foreach(var s in b.Player.Squads)s.Energy=100;
        if(mode=="骑队护帅" || mode=="骑队护帅·鸣金")
            b.Enemy.CommanderGuardId=b.Enemy.Squads.Single(s=>s.Unit==UnitType.Cavalry).Id;
        if(mode=="骑队护帅·鸣金")
            orders.Add(new BattleCommand{Id="recall-pursuers",Tick=41,Side=BattleSide.Player,Type=CommandType.EndPursuit});
        if(mode=="拒马疑兵"){
            StanceAt(Stance.Steady);
            foreach(int tick in new[]{32,91,150})orders.Add(new(){Id=$"feint/{tick}",Tick=tick,Type=CommandType.Feint,TargetSquadId=b.Enemy.Squads[0].Id});
        }
        if(mode=="无林坚守"){b.Woodland=Array.Empty<CoverPatch>();StanceAt(Stance.Steady);}
        if(mode=="轮换"){
            b.Player.Squads.Last().Role=SquadRole.Reserve;
            orders.Add(new(){Id="rotate",Type=CommandType.DeployReserve,Tick=35,SquadId=b.Player.Squads.Last().Id});
        }
        if(mode=="迟攻")StanceAt(Stance.Assault,110);
        b.Commands=orders.ToArray();return b;
    }

    static IEnumerable<string> Modes(string id)
    {
        yield return "自动";yield return "失策";yield return "进取";
        yield return "双AI委托";
        if(id=="B04")yield return "野战对照";
        if(id=="B02")yield return "迎骑反击";
        if(id=="B07")yield return "满精力对照";
        if(id=="B08")yield return "骑队护帅";
        if(id=="B08")yield return "骑队护帅·鸣金";
        if(id=="B03")yield return "拒马疑兵";
        if(id=="B04")yield return "无林坚守";
        if(id=="B07")yield return "轮换";
        if(id=="XZ")yield return "迟攻";
    }

    internal static int Replay(string path)
    {
        using var reader=File.OpenText(path);
        var settings=new JsonSerializerSettings{FloatParseHandling=FloatParseHandling.Decimal};
        var header=JsonConvert.DeserializeObject<JObject>(reader.ReadLine()!,settings)!;
        var rules=header["rules"]!.ToObject<FieldRules>()!;
        var input=header["input"]!.ToObject<BattleInputSnapshot>()!;
        string? line,last=null;
        while((line=reader.ReadLine())!=null)last=line;
        var footer=JsonConvert.DeserializeObject<JObject>(last??"",settings);
        if(footer?["orders"]==null || footer["report"]==null)throw new InvalidDataException("Incomplete player trace");
        input.Commands=input.Commands.Concat(footer["orders"]!.ToObject<BattleCommand[]>()!).ToArray();
        var replay=FieldBattleSimulation.Delegate(rules,input);
        var expected=footer["report"]!.ToObject<BattleResultReport>()!;
        // Unity and .NET can preserve different decimal scales for the same position.
        var actualTree=JsonConvert.DeserializeObject<JObject>(Encode(replay),settings);
        var expectedTree=JsonConvert.DeserializeObject<JObject>(Encode(expected),settings);
        bool equal=JToken.DeepEquals(actualTree,expectedTree);
        Console.WriteLine($"{replay.BattleId} {replay.Outcome} {replay.ElapsedTicks} ticks; report match = {equal}");
        return equal?0:1;
    }

    internal static int Run(string[] args)
    {
        if(args.Length is <2 or >4 || (args.Length==4 && args[3]!="--trace")){Console.Error.WriteLine("--gate1 <output-directory> [B01..B09|XZ|all] [--trace]");return 2;}
        string dir=args[1];Directory.CreateDirectory(dir);
        var ids=Enumerable.Range(1,9).Select(n=>$"B{n:00}").Append("XZ").ToArray();
        if(args.Length>=3 && args[2]!="all"){if(!ids.Contains(args[2]))return 2;ids=new[]{args[2]};}
        using var summary=new StreamWriter(Path.Combine(dir,"results.jsonl"));
        using var table=new StreamWriter(Path.Combine(dir,"report.md"));
        table.WriteLine("|场景|种子|指令|结果|判定/结束秒|造成整数减员的攻击 我/敌|归队 我/敌|阵亡 我/敌|逃散 我/敌|被俘 我/敌|\n|---|---:|---|---|---|---|---|---|---|---|");
        foreach(var id in ids)foreach(var mode in Modes(id))foreach(uint offset in new uint[]{0,1,2}){
            var rules=Load<FieldRules>("balance_battle_v01");var b=Scenario(id,rules,mode);
            b.Seed=(id=="XZ"?b.Seed:1011)+offset;var sim=new FieldBattleSimulation(rules,b);
            using var log=args.Last()=="--trace"?new StreamWriter(Path.Combine(dir,$"{id}-{mode}-{b.Seed}.jsonl")):null;
            log?.WriteLine(Encode(new{input=b,rules}));
            if(log!=null)sim.Trace=entry=>log.WriteLine(Encode(entry));
            int[] hits={0,0};var routs=new List<BattleEvent>();var counts=new SortedDictionary<string,int>();var last=new Dictionary<string,int>();
            while(!sim.Complete){
                var step=sim.Advance(Array.Empty<BattleCommand>());
                foreach(var h in sim.LastImpacts){hits[(int)sim.Squads.Single(s=>s.Id==h.Source).Side]++;last[h.Source]=sim.Tick;}
                routs.AddRange(step.Events.Where(e=>e.Type=="Rout" || e.Type=="Escape" || e.Type=="Enclosed" || e.Type=="Capture"));
                foreach(var e in step.Events)counts[e.Type]=counts.GetValueOrDefault(e.Type)+1;
                log?.WriteLine(Encode(new{step,sim.LastImpacts,squads=sim.Squads.Select(s=>new{s.Id,s.Unit,s.Soldiers,s.X,s.Y,s.FacingOctant,s.TargetId,s.Active,s.Moving,s.Reserve,s.Concealed,s.Routed,s.Flight,s.Morale,s.Formation,s.Energy,lastEffectiveAttack=last.GetValueOrDefault(s.Id)})}));
            }
            var report=sim.Report();var ledgers=report.Armies.Select(a=>a.Squads).ToArray();
            if(ledgers.SelectMany(a=>a).Any(s=>s.Initial!=s.Returned+s.Dead+s.LightWounded+s.HeavyWounded+s.Captured+s.Escaped))throw new InvalidDataException("Unbalanced ledger");
            string Pair(Func<SquadLedger,int> get)=>string.Join("/",ledgers.Select(a=>a.Sum(get)));
            var row=new{id,mode,b.Seed,b.Commands,b.Defender,b.DefenseTargetTicks,hits,counts,routs,report,morale=sim.Squads.Select(s=>new{s.Id,s.Morale})};
            summary.WriteLine(Encode(row));log?.WriteLine(Encode(row));
            table.WriteLine($"|{id}|{b.Seed}|{mode}|{report.Outcome}|{report.DecisionTick}/{report.ElapsedTicks}|{string.Join("/",hits)}|{Pair(s=>s.Returned)}|{Pair(s=>s.Dead)}|{Pair(s=>s.Escaped)}|{Pair(s=>s.Captured)}|");
        }
        return 0;
    }
}
