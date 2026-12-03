using Lightkeeper.Functions.Cards;

namespace Lightkeeper.Functions.Tests.TestSupport;

/// <summary>Reads back the fact rows <see cref="CardStyle.Card"/> renders, in column order.</summary>
internal static class FactRows
{
    /// <summary>Stands in for a row's color when it is subtle rather than colored.</summary>
    public const string Subtle = "subtle";

    /// <summary>Each row's label and value; checks the symbol and name are bold, in columns of their own, and share the value's color and subtlety.</summary>
    public static IReadOnlyList<(string Label, string Value, string? Color)> Read(AdaptiveElement facts) => facts switch
    {
        AdaptiveColumnSet set => [.. set.Columns.SelectMany(column => column.Items.Select(Row))],
        _ => [.. Assert.IsType<AdaptiveContainer>(facts).Items.Select(Row)],
    };

    /// <summary>Each row's value and color by its <see cref="CardFact.Label"/>.</summary>
    public static Dictionary<string, (string Value, string? Color)> ByLabel(AdaptiveElement facts) => Read(facts).ToDictionary(f => f.Label, f => (f.Value, f.Color));

    private static (string Label, string Value, string? Color) Row(AdaptiveElement row)
    {
        var columns = Assert.IsType<AdaptiveColumnSet>(row).Columns;
        Assert.Equal(3, columns.Count);
        var (symbol, name, value) = (Block(columns[0]), Block(columns[1]), Block(columns[2]));
        Assert.All([symbol, name], label => Assert.Equal("Bolder", label.Weight));
        Assert.All([symbol, name], label => Assert.Equal((value.Color, value.IsSubtle), (label.Color, label.IsSubtle)));
        return ($"{symbol.Text} {name.Text}", value.Text, value.IsSubtle == true ? Subtle : value.Color);
    }

    private static AdaptiveTextBlock Block(AdaptiveColumn column) => Assert.IsType<AdaptiveTextBlock>(Assert.Single(column.Items));
}
