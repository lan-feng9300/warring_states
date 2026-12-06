using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using WarringStates.BattleCore;
using WarringStates.BattleCore.FieldBattle;
using WarringStates.CampaignCore;

internal static class CampaignFieldPreview
{
    internal const string Usage = "FieldBattle.Cli --campaign-preview <我方军团> <敌方军团> [种子]";

    internal static int Run(string[] args)
    {
        uint seed = 1011;
        if (args.Length is < 3 or > 4 || (args.Length == 4 && !uint.TryParse(args[3], out seed)))
        {
            Console.Error.WriteLine(Usage);
            return 2;
        }

        var campaignConfig = Load<CampaignConfig>("campaign_v01.json");
        Load<RealmScenario>("realms29.json").Apply(campaignConfig);
        var world = new Campaign(campaignConfig, unchecked((int)seed));
        if (!world.Armies.TryGetValue(args[1], out var player) ||
            !world.Armies.TryGetValue(args[2], out var enemy) ||
            player.Nation == enemy.Nation || player.Soldiers <= 0 || enemy.Soldiers <= 0)
        {
            Console.Error.WriteLine("请选择不同国家的两支有兵军团。可用军团：" +
                string.Join("、", world.Armies.Keys.OrderBy(id => id, StringComparer.Ordinal)));
            return 2;
        }

        var rules = Load<FieldRules>("balance_battle_v01.json");
        var template = Load<FixtureConfig>("fixtures_b01_b06.json").Battles.Single(b => b.Id == "B01");
        var snapshot = new BattleInputSnapshot
        {
            BattleId = $"preview/{world.Turn}/{player.Id}/{enemy.Id}",
            Seed = seed, RulesVersion = rules.Version, CommandBattle = true,
            Player = Muster(player, template.Player),
            Enemy = Muster(enemy, template.Enemy)
        };
        var report = FieldBattleSimulation.Delegate(rules, snapshot);
        Console.WriteLine(JsonConvert.SerializeObject(new { snapshot, report }, Formatting.Indented,
            new StringEnumConverter()));
        return 0;
    }

    private static T Load<T>(string name) where T : class =>
        JsonConvert.DeserializeObject<T>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name)))
        ?? throw new InvalidDataException(name);

    // Campaign armies track total strength. Use the fixture as relative weights and
    // give residual soldiers to the largest remainders, in stable deployment order.
    private static ArmyInput Muster(Army army, SideFixture template)
    {
        var weights = template.Squads;
        long totalWeight = weights.Sum(s => (long)s.Soldiers);
        var products = weights.Select(s => (long)army.Soldiers * s.Soldiers).ToArray();
        var counts = products.Select(n => (int)(n / totalWeight)).ToArray();
        foreach (int index in Enumerable.Range(0, counts.Length)
            .OrderByDescending(i => products[i] % totalWeight).Take(army.Soldiers - counts.Sum()))
            counts[index]++;

        return new ArmyInput
        {
            CommanderId = string.IsNullOrWhiteSpace(army.Commander) ? army.Id : army.Commander,
            Controller = template.AiTemplate, Stance = template.InitialStance, Shape = ArmyFormation.Arrowhead,
            Squads = weights.Select((s, i) => new SquadFixture
            {
                Id = army.Id + "/" + s.Id, Soldiers = counts[i], Unit = s.Unit, Role = s.Role,
                Column = s.Column, Row = s.Row, FacingOctant = s.FacingOctant,
                Training = army.Training, Energy = army.Energy, Morale = s.Morale, Formation = s.Formation
            }).Where(s => s.Soldiers > 0).ToArray()
        };
    }
}
