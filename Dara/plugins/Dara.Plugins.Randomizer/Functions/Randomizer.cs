using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Dara.Plugins.Randomizer.Functions;

// sample plugin: dice, picks, teams and coins for games and for sharing work in a group. A hidden seed fixed by the
// installation makes every call repeatable for a show; without it every call draws anew. Lists come as text separated by
// commas, because a parameter takes no list; a name given twice is an error, so nothing is picked or placed twice
public class Randomizer
{
    private const string DicePattern = @"^\d{1,2}d\d{1,4}([+-]\d{1,3})?$";
    private const int MaxDice = 20;
    private const int MaxSides = 1000;

    public string RollDice([RegularExpression(DicePattern)] string notation = "1d6", int? seed = null)
    {
        var match = Regex.Match(notation.Trim().ToLowerInvariant(), @"^([0-9]{1,2})d([0-9]{1,4})([+-][0-9]{1,3})?$");
        if (!match.Success)
            throw new ArgumentException($"{notation} is not dice like 2d6+1", nameof(notation));

        var dice = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
        var sides = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
        var modifier = match.Groups[3].Success ? int.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture) : 0;
        if (dice is < 1 or > MaxDice)
            throw new ArgumentOutOfRangeException(nameof(notation), $"roll 1 to {MaxDice} dice at once");

        if (sides is < 2 or > MaxSides)
            throw new ArgumentOutOfRangeException(nameof(notation), $"a die has 2 to {MaxSides} sides");

        var random = Generator(seed);
        Animate(() => string.Join(", ", Enumerable.Range(0, dice).Select(_ => Random.Shared.Next(1, sides + 1))));
        var rolls = Enumerable.Range(0, dice).Select(_ => random.Next(1, sides + 1)).ToList();
        var shownModifier = modifier == 0 ? "" : modifier > 0 ? $" +{modifier}" : $" {modifier}";
        var result = $"{match.Value}: {string.Join(", ", rolls)}{shownModifier} = {rolls.Sum() + modifier}";
        Console.WriteLine(result);
        return result;
    }

    public string PickRandom(
        [StringLength(2000)] string options,
        [Range(1, 20)] int count = 1,
        int? seed = null,
        int maxItems = 100)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        var items = Items(options, nameof(options), maxItems);
        if (count > items.Length)
            throw new ArgumentOutOfRangeException(nameof(count), $"cannot pick {count} of {items.Length} items without repeating");

        var random = Generator(seed);
        Animate(() => items[Random.Shared.Next(items.Length)]);
        random.Shuffle(items);
        var result = string.Join(", ", items.Take(count));
        Console.WriteLine($"picked {result}");
        return result;
    }

    public string SplitIntoTeams(
        [StringLength(2000)] string names,
        [Range(2, 10)] int teams = 2,
        int? seed = null,
        int maxItems = 100)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(teams, 2);
        var people = Items(names, nameof(names), maxItems);
        if (people.Length < teams)
            throw new ArgumentOutOfRangeException(nameof(teams), $"{people.Length} names are too few for {teams} teams");

        var random = Generator(seed);
        Animate(() => string.Join(", ", people.OrderBy(_ => Random.Shared.Next()).Take(teams)));
        random.Shuffle(people);

        // dealt in turn, so the teams differ by one person at most
        var lines = Enumerable.Range(0, teams)
            .Select(team => $"Team {team + 1}: {string.Join(", ", people.Where((_, index) => index % teams == team))}");
        var result = string.Join("\n", lines);
        Console.WriteLine(result);
        return result;
    }

    public string FlipCoin(int? seed = null)
    {
        var random = Generator(seed);
        Animate(() => Random.Shared.Next(2) == 0 ? "heads" : "tails");
        var result = random.Next(2) == 0 ? "heads" : "tails";
        Console.WriteLine(result);
        return result;
    }

    // a seed gives the same draw on every call; the shared generator is safe for parallel calls
    private static Random Generator(int? seed)
    {
        return seed is { } value ? new Random(value) : Random.Shared;
    }

    private static string[] Items(string list, string name, int maxItems)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxItems, 1);
        var items = list.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (items.Length == 0)
            throw new ArgumentException("the list is empty, separate the items by commas", name);

        if (items.Length > maxItems)
            throw new ArgumentException($"the list has {items.Length} items, more than {maxItems}", name);

        var twice = items.GroupBy(item => item, StringComparer.OrdinalIgnoreCase).FirstOrDefault(group => group.Count() > 1);
        if (twice is not null)
            throw new ArgumentException($"{twice.Key} is on the list twice", name);

        return items;
    }

    // three short lines of drawing in the window of the plugin, from their own generator, so a seeded result stays the same
    private static void Animate(Func<string> frame)
    {
        for (var line = 0; line < 3; line++)
        {
            Console.WriteLine($"... {frame()}");
            Thread.Sleep(80);
        }
    }
}
