using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using WarringStates.BattleCore;
using WarringStates.BattleCore.FieldBattle;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args.Length == 2 && args[0] == "--replay-field") return GateOne.Replay(args[1]);
if (args.FirstOrDefault() == "--gate1") return GateOne.Run(args);
if (args.FirstOrDefault() == "--campaign-preview")
    return CampaignFieldPreview.Run(args);
if (args.Length > 1 || (args.Length == 1 && !uint.TryParse(args[0], out _)))
{
    Console.Error.WriteLine("Usage: FieldBattle.Cli [unsigned-seed]");
    Console.Error.WriteLine(CampaignFieldPreview.Usage);
    return 2;
}
uint seed = args.Length == 0 ? 1011u : uint.Parse(args[0]);
var rules = JsonConvert.DeserializeObject<FieldRules>(
    File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "balance_battle_v01.json")),
    new JsonSerializerSettings { MissingMemberHandling = MissingMemberHandling.Error })!;
var cases = new[]
{
    ("韩 6000 / 郑 4000", 4000, AiTemplate.CentralBreakthrough, AiTemplate.SteadyAttrition),
    ("韩 6000 / 魏 10000", 10000, AiTemplate.FlankEnvelopment, AiTemplate.CentralBreakthrough),
    ("镜像 6000 / 6000", 6000, AiTemplate.CentralBreakthrough, AiTemplate.CentralBreakthrough)
};
Console.WriteLine($"规则 {rules.Version}  种子 {seed}  高光为双方总计");
Console.WriteLine("战局 | 结果 | 判定秒 | 追捕秒 | 总秒 | 枪 | 盾 | 弓 | 骑 | 计算毫秒 | 战报 SHA-256");
foreach (var (name, enemyTotal, left, right) in cases)
{
    var input = new BattleInputSnapshot { BattleId = name, RulesVersion = rules.Version, Seed = seed,
        Player = Army("A", 6000, left), Enemy = Army("B", enemyTotal, right, reverse: enemyTotal != 6000) };
    var timer = Stopwatch.StartNew();
    var report = FieldBattleSimulation.Delegate(rules, input);
    timer.Stop();
    var counts = Enumerable.Range(0, 4).Select(i => report.Armies.Sum(a => a.HighlightCounts[i]));
    var hash = SHA256.HashData(Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(report)));
    Console.WriteLine($"{name} | {report.Outcome} | {report.DecisionTick} | {report.ElapsedTicks - report.DecisionTick} | " +
        $"{report.ElapsedTicks} | {string.Join(" | ", counts)} | {timer.Elapsed.TotalMilliseconds:F2} | {Convert.ToHexString(hash)}");
}
return 0;

static ArmyInput Army(string prefix, int total, AiTemplate controller, bool reverse = false)
{
    var deployment = new[]
    {
        (UnitType.Spear, 0, 3, 20), (UnitType.Shield, 2, 3, 20), (UnitType.Shield, 4, 3, 15),
        (UnitType.Archer, 1, 1, 15), (UnitType.Cavalry, 5, 3, 20), (UnitType.Spear, 3, 0, 10)
    };
    return new ArmyInput { CommanderId = prefix + "-general", Controller = controller, Stance = Stance.Assault,
        Squads = deployment.Select((d, i) => new SquadFixture { Id = prefix + i, Unit = d.Item1,
            Column = reverse ? 5 - d.Item2 : d.Item2, Row = d.Item3, Soldiers = total * d.Item4 / 100, Training = 75, Energy = 85, Formation = 85,
            Morale = 75, Role = i == deployment.Length - 1 ? SquadRole.Reserve : SquadRole.Frontline }).ToArray() };
}
