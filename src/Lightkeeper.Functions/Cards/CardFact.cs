namespace Lightkeeper.Functions.Cards;

/// <summary>
/// The label of one fact on a card, such as <c>👤 Author</c>. <paramref name="Color"/> colors the bold label and the fact's value alike; null leaves both in the
/// default color. <paramref name="IsSubtle"/> dims both, like the active pull request list's <c>Required:</c> label.
/// </summary>
public sealed record CardFact(string Symbol, string Name, string? Color = null, bool IsSubtle = false)
{
    /// <summary>The symbol and name as one line of text.</summary>
    public string Label => $"{Symbol} {Name}";
}
