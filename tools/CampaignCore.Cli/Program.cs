using Newtonsoft.Json;
using WarringStates.CampaignCore;
using System.Globalization;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args.Length == 0 || args[0] is not ("simulate" or "compare"))
{
    Console.Error.WriteLine("Usage: simulate [--years 10|20] [--seed 1011] [--route peace|farm] or compare [--seed 1011]");
    return 2;
}
int months = 18, seed = 1011;
bool details = false;
string route = "peace";
for (int i = 1; i < args.Length; i += 2)
{
    if (args[i] == "--details") { details = true; i--; continue; }
    if (i + 1 >= args.Length) return 2;
    switch (args[i])
    {
        case "--years" when int.TryParse(args[i + 1], out int years) && years is >= 1 and <= 20: months = 12 * years; break;
        case "--seed" when int.TryParse(args[i + 1], out seed): break;
        case "--route" when args[i + 1] is "peace" or "farm": route = args[i + 1]; break;
        default: return 2;
    }
}
var config = JsonConvert.DeserializeObject<CampaignConfig>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "config", "campaign_v01.json")))!;
foreach (var strategy in args[0] == "compare" ? new[] { "peace", "farm" } : new[] { route })
{
    var world = new Campaign(config, seed);
    foreach (var post in config.Officers.Keys) world.Appoint("Han", post, post);
    while (world.Month < months)
    {
        if (world.Turn % 36 == 0) world.SelectPolicy("Han", strategy == "peace" ? "Trade" : "Rest");
        if (world.Turn % 9 == 0)
        {
            world.OfferPeace("Han", "Zhao", world.PeaceQuote("Han","Zhao"));
            if (strategy == "peace" || world.Cities["Farm"].Owner == "Han") world.OfferPeace("Han", "Wei", world.PeaceQuote("Han","Wei"));
            else if (world.Cities["Farm"].Owner != "Han") world.March("Han1", "Farm");
        }
        if (strategy == "farm" && world.Cities["Farm"].Owner == "Han" && !world.AtPeace("Han", "Wei"))
            world.OfferPeace("Han", "Wei", world.PeaceQuote("Han","Wei"));
        world.AdvanceTurn();
    }
    if (details)
    {
        foreach (var row in world.Ledger)
            Console.WriteLine($"turn={row.Turn} {row.Nation} {row.Reason} silver={row.Silver:+0.00;-0.00;0} grain={row.Grain:+0.00;-0.00;0} stability={row.Stability}");
        foreach (var action in world.Events) Console.WriteLine(action);
    }
    var n = world.Nations["Han"];
    Console.WriteLine($"{strategy} seed={seed} months={months} silver={n.Silver:F2} grain={n.Grain:F2} stability={n.Stability} land={string.Join(",", world.Cities.Where(c => c.Value.Owner == "Han").Select(c => c.Key))} effective={world.Armies.Values.Where(a => a.Nation == "Han").Sum(a => a.Soldiers)}");
    Console.WriteLine($"population={world.InitialPopulation}+{world.Births}-{world.Dead}={world.Population}; events={world.Events.Count}; postings={world.Ledger.Count}");
    foreach (var id in world.Nations.Keys)
        Console.WriteLine($"{id}: marches={world.Events.Count(e => e.Contains(" march " + id))} captures={world.Events.Count(e => e.Contains(" capture " + id))} trucePaid={-world.Ledger.Where(e => e.Nation == id && e.Reason == "和议" && e.Silver < 0).Sum(e => e.Silver)}");
}
return 0;
