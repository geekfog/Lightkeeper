using Lightkeeper.Functions.Cards;

namespace Lightkeeper.Functions.Tests.TestSupport;

/// <summary>Reads back the markdown details <see cref="CardStyle.Card"/> renders under a separator line.</summary>
internal static class DetailBlocks
{
    /// <summary>Each block's text and whether it is subtle; checks the details sit under a separator line.</summary>
    public static IReadOnlyList<(string Text, bool IsSubtle)> Read(AdaptiveElement details)
    {
        var container = Assert.IsType<AdaptiveContainer>(details);
        Assert.True(container.Separator);
        return [.. container.Items.Select(item => Assert.IsType<AdaptiveTextBlock>(item)).Select(block => (block.Text, block.IsSubtle == true))];
    }
}
