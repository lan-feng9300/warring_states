using Newtonsoft.Json;
using WarringStates.BattleCore;

if (args.Length > 1)
{
    Console.Error.WriteLine("Usage: BattleCore.Cli [B01...B06]");
    return 2;
}

try
{
    var balance = ReadConfig<BalanceConfig>("balance_v01.json");
    var fixtures = ReadConfig<FixtureConfig>("fixtures_b01_b06.json");

    if (balance.Version != fixtures.Version)
    {
        Console.Error.WriteLine("Balance and fixture versions must match.");
        return 1;
    }

    var battles = args.Length == 0 ? fixtures.Battles :
        fixtures.Battles.Where(battle => battle.Id.Equals(args[0], StringComparison.OrdinalIgnoreCase)).ToArray();

    if (battles.Length == 0)
    {
        Console.Error.WriteLine("No matching battle fixture.");
        return 2;
    }

    Console.WriteLine($"Phase 0 config preview · {balance.Version} · tick {balance.TickSeconds}s");
    foreach (var battle in battles)
    {
        Console.WriteLine($"{battle.Id} {battle.Title} | {battle.Terrain}/{battle.Objective} | " +
            $"{battle.Player.Squads.Sum(squad => squad.Soldiers)} vs {battle.Enemy.Squads.Sum(squad => squad.Soldiers)} | " +
            $"seeds: {string.Join(", ", battle.Seeds)}");
    }

    return 0;
}
catch (Exception exception) when (exception is IOException or JsonException)
{
    Console.Error.WriteLine(exception.Message);
    return 1;
}

static T ReadConfig<T>(string fileName) where T : class
{
    var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "config", fileName));
    return JsonConvert.DeserializeObject<T>(json, new JsonSerializerSettings
    {
        MissingMemberHandling = MissingMemberHandling.Error
    }) ?? throw new JsonSerializationException($"Empty configuration: {fileName}");
}
