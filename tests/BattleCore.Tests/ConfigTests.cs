using Newtonsoft.Json;
using NUnit.Framework;
using WarringStates.BattleCore;

namespace WarringStates.BattleCore.Tests;

public sealed class ConfigTests
{
    [Test]
    public void ShippedFixturesMatchGate1AInputs()
    {
        var balance = ReadConfig<BalanceConfig>("balance_v01.json");
        var fixtures = ReadConfig<FixtureConfig>("fixtures_b01_b06.json");
        var expectedTotals = new[]
        {
            ("B01", 6000, 10000),
            ("B02", 10000, 10000),
            ("B03", 10000, 6000),
            ("B04", 3000, 8000),
            ("B05", 8000, 8000),
            ("B06", 8000, 8000)
        };

        Assert.That(fixtures.Version, Is.EqualTo(balance.Version));
        Assert.That(balance.TickSeconds, Is.EqualTo(1));
        Assert.That(fixtures.Battles.Select(battle => (
            battle.Id, Total(battle.Player), Total(battle.Enemy))), Is.EqualTo(expectedTotals));

        foreach (var battle in fixtures.Battles)
        {
            Assert.That(battle.Seeds.Distinct().Count(), Is.EqualTo(3), battle.Id);
            foreach (var side in new[] { battle.Player, battle.Enemy })
            {
                var label = $"{battle.Id} {side.Name}";
                Assert.That(side.Squads.Length, Is.InRange(1, balance.Battlefield.MaxSquadsPerSide), label);
                Assert.That(side.Squads.Count(squad => squad.Role == SquadRole.Reserve),
                    Is.LessThanOrEqualTo(balance.Battlefield.MaxReserveSquadsPerSide), label);
                Assert.That(side.Squads.Select(squad => (squad.Column, squad.Row)).Distinct().Count(),
                    Is.EqualTo(side.Squads.Length), label);
                Assert.That(side.Squads.Select(squad => squad.Id).Distinct().Count(),
                    Is.EqualTo(side.Squads.Length), label);
                foreach (var squad in side.Squads)
                {
                    Assert.That(squad.Column, Is.InRange(0, balance.Battlefield.DeploymentColumns - 1), label);
                    Assert.That(squad.Row, Is.InRange(0, balance.Battlefield.DeploymentRows - 1), label);
                    Assert.That(squad.Soldiers, Is.Positive, label);
                }

                foreach (var officer in new[] { side.Commander, side.Vanguard, side.Strategist }.OfType<OfficerFixture>())
                {
                    Assert.That(side.Squads.Any(squad => squad.Id == officer.SquadId), Is.True, officer.Id);
                }
            }
        }

        Assert.That(fixtures.Battles.Select(battle => battle.Enemy.AiTemplate).Distinct(),
            Is.EquivalentTo(Enum.GetValues<AiTemplate>()));

        var tutorial = fixtures.Battles.Single(battle => battle.Id == "B01");
        Assert.That(tutorial.Player.Commander.Command, Is.EqualTo(91m));
        Assert.That(tutorial.Enemy.Commander.Command, Is.EqualTo(76m));
        Assert.That(tutorial.Player.Squads.Select(squad => (squad.Training, squad.Morale, squad.Energy)),
            Is.All.EqualTo((80m, (decimal?)75m, 95m)));
        Assert.That(tutorial.Enemy.Squads.Select(squad => (squad.Training, squad.Morale, squad.Energy)),
            Is.All.EqualTo((70m, (decimal?)65m, 60m)));

        var defense = fixtures.Battles.Single(battle => battle.Id == "B04");
        Assert.That(defense.Terrain, Is.EqualTo(TerrainType.Pass));
        Assert.That(defense.Objective, Is.EqualTo(BattleObjective.Defense));
        Assert.That(defense.DefenseTargetTicks, Is.EqualTo(120));

        foreach (var distribution in new[]
        {
            balance.CasualtySplit.VictoryOrOrderlyWithdrawal,
            balance.CasualtySplit.EnclosedDefeat,
            balance.CasualtySplit.Other
        })
        {
            Assert.That(distribution.Dead + distribution.Wounded + distribution.Dispersed + distribution.Captured,
                Is.EqualTo(1m));
        }
        Assert.That(balance.CasualtySplit.LightWoundFraction + balance.CasualtySplit.HeavyWoundFraction,
            Is.EqualTo(1m));
    }

    private static int Total(SideFixture side) => side.Squads.Sum(squad => squad.Soldiers);

    private static T ReadConfig<T>(string fileName) where T : class
    {
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "config", fileName));
        return JsonConvert.DeserializeObject<T>(json, new JsonSerializerSettings
        {
            MissingMemberHandling = MissingMemberHandling.Error
        }) ?? throw new JsonSerializationException($"Empty configuration: {fileName}");
    }
}
