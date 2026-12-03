using System.Globalization;
using Lightkeeper.Functions.Models;

namespace Lightkeeper.Functions.Cards;

/// <summary>Display rules shared by every card formatter.</summary>
public static class CardStyle
{
    /// <summary>Emoji and Adaptive Card colors for one outcome. <paramref name="ContainerStyle"/> tints the header; <paramref name="TextColor"/> colors its title.</summary>
    /// <param name="BackgroundColor">A <c>#RRGGBB</c> header color for outcomes no style matches; <paramref name="ContainerStyle"/> remains the fallback, and all header text uses <paramref name="TextColor"/>.</param>
    public sealed record Tone(string Emoji, string ContainerStyle, string TextColor, string? BackgroundColor = null);

    /// <summary>The Adaptive Card text colors Lightkeeper uses, by hue; each Teams theme picks its own shade.</summary>
    public static class TextColors
    {
        public const string Green = "good";
        public const string Amber = "warning";
        public const string Red = "attention";
        public const string Blue = "accent";

        /// <summary>A lighter white than the default text in dark themes.</summary>
        public const string Light = "light";
    }

    public static readonly Tone Success = new("✅", "good", TextColors.Green);
    public static readonly Tone Warning = new("⚠️", "warning", TextColors.Amber);
    public static readonly Tone Failure = new("❌", "attention", TextColors.Red);
    public static readonly Tone Neutral = new("⏹️", "emphasis", TextColors.Light, "#4B5563");
    public static readonly Tone Review = new("🔀", "accent", TextColors.Blue);
    public static readonly Tone Info = new("🔔", "emphasis", TextColors.Light, "#1F5F5B");
    public static readonly Tone WorkItem = new("📋", "emphasis", TextColors.Light, "#4A2C6D");

    /// <summary>Amber, for a person's name and its <see cref="CardSymbols.Person"/> or <see cref="CardSymbols.People"/> symbol.</summary>
    public const string PersonColor = TextColors.Amber;

    /// <summary>Blue, for a date or an age and its symbol.</summary>
    public const string TimeColor = TextColors.Blue;

    /// <summary>Green, for a repository or branch and its symbol in the active pull request list.</summary>
    public const string RepositoryColor = TextColors.Green;

    /// <summary>The project fact, on every card that shows one.</summary>
    public static readonly CardFact ProjectFact = new(CardSymbols.Folder, "Project");

    /// <summary>
    /// Fact names sit in a column this many pixels wide per character of the longest name, so the values line up like a fact set's; column widths take only
    /// exact pixels. A name wider than the estimate wraps within its column.
    /// </summary>
    private const int FactLabelPixelsPerCharacter = 8;

    /// <summary>Each fact's symbol is centered in a column this wide, so names start in line however wide their symbols draw.</summary>
    private const string FactSymbolColumnWidth = "20px";
    private const string CenterAlignment = "Center";
    private const string PixelUnit = "px";
    private const string BolderWeight = "Bolder";
    private const string NoSpacing = "None";

    private const string Ellipsis = "…";
    internal const string RightAlignment = "Right";
    private const string ButtonSpacing = "Small";
    private static readonly char[] MarkdownBlockMarkers = ['#', '>'];

    /// <summary>The RFC 3339 form the Adaptive Card <c>DATE</c> and <c>TIME</c> functions require.</summary>
    private const string CardDateTimeFormat = "yyyy-MM-dd'T'HH:mm:ss'Z'";
    private const string HeadingMarker = "#";
    private const string BoldMarker = "**";
    private const string CR = "\r";
    private const string LF = "\n";

    private static readonly Dictionary<string, Tone> BuildResultTones = new(StringComparer.OrdinalIgnoreCase)
    {
        [BuildResults.Succeeded] = Success,
        [BuildResults.PartiallySucceeded] = Warning,
        [BuildResults.Failed] = Failure,
        [BuildResults.Canceled] = Neutral,
    };

    /// <summary>Display names for Azure DevOps build reasons (Build REST API BuildReason enumeration); unknown reasons show as sent.</summary>
    private static readonly Dictionary<string, string> BuildReasons = new(StringComparer.OrdinalIgnoreCase)
    {
        ["manual"] = "Manual",
        ["individualCI"] = "CI",
        ["batchedCI"] = "Batched CI",
        ["schedule"] = "Scheduled",
        ["scheduleForced"] = "Scheduled (forced)",
        ["userCreated"] = "User created",
        ["validateShelveset"] = "Validate shelveset",
        ["checkInShelveset"] = "Gated check-in",
        ["pullRequest"] = "Pull request",
        ["buildCompletion"] = "Build completion",
        ["resourceTrigger"] = "Resource trigger",
        ["triggered"] = "Triggered",
    };

    public static Tone BuildResult(string result) => BuildResultTones.TryGetValue(result, out var tone) ? tone : Neutral;

    public static string BuildReason(string reason) => BuildReasons.TryGetValue(reason, out var name) ? name : reason;

    /// <summary>A date and time Teams shows in each viewer's own time zone, such as <c>Sat, Nov 21, 2026 7:44 AM</c>. Works in text blocks.</summary>
    public static string LocalDateTime(DateTimeOffset value) => $"{LocalDate(value)} {{{{TIME({CardUtc(value)})}}}}";

    /// <summary>A date Teams shows in each viewer's own time zone, such as <c>Fri, Apr 24, 2026</c>. Works in text blocks.</summary>
    public static string LocalDate(DateTimeOffset value) => $"{{{{DATE({CardUtc(value)}, SHORT)}}}}";

    private static string CardUtc(DateTimeOffset value) => value.UtcDateTime.ToString(CardDateTimeFormat, CultureInfo.InvariantCulture);

    /// <summary>Compact duration such as <c>1h 02m 05s</c>, <c>1m 18s</c>, or <c>9s</c>.</summary>
    public static string Duration(TimeSpan value) => value switch
    {
        { TotalHours: >= 1 } => string.Create(CultureInfo.InvariantCulture, $"{(int)value.TotalHours}h {value.Minutes:00}m {value.Seconds:00}s"),
        { TotalMinutes: >= 1 } => string.Create(CultureInfo.InvariantCulture, $"{value.Minutes}m {value.Seconds:00}s"),
        _ => string.Create(CultureInfo.InvariantCulture, $"{Math.Max(0, value.Seconds)}s"),
    };

    /// <summary>
    /// Plain one-paragraph text cut to <paramref name="maxChars"/>, ending with an ellipsis when cut; null when nothing is left.
    /// Heading and quote markers are dropped from each line so a markdown description cannot render as one giant heading.
    /// </summary>
    public static string? Excerpt(string? text, int maxChars)
    {
        var lines = (text ?? string.Empty).Split('\n').Select(line => line.Trim().TrimStart(MarkdownBlockMarkers).Trim());
        var collapsed = string.Join(' ', string.Join(' ', lines).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return collapsed.Length == 0 ? null : Truncate(collapsed, maxChars);
    }

    /// <summary>The text cut to <paramref name="maxChars"/>, ending with an ellipsis when cut.</summary>
    public static string Truncate(string text, int maxChars) =>
        text.Length <= maxChars ? text : text[..(maxChars - Ellipsis.Length)].TrimEnd() + Ellipsis;

    /// <summary>
    /// Markdown kept with its line breaks, so lists, bold, and links render. Headings become bold lines so they cannot fill the card.
    /// Whole lines are kept up to <paramref name="maxChars"/>, ending with an ellipsis when cut; null when blank.
    /// </summary>
    public static string? MarkdownExcerpt(string? text, int maxChars)
    {
        var lines = (text ?? string.Empty).Replace(CR + LF, LF, StringComparison.Ordinal).Trim().Split(LF).Select(HeadingToBold).ToList();
        if (lines is [""]) return null;

        List<string> kept = [];
        var length = 0;
        foreach (var line in lines)
        {
            if (length + line.Length > maxChars)
            {
                if (kept.Count == 0) kept.Add(line[..(maxChars - Ellipsis.Length)].TrimEnd());
                return string.Join(LF, kept).TrimEnd() + Ellipsis;
            }

            kept.Add(line);
            length += line.Length + LF.Length;
        }

        return string.Join(LF, kept);
    }

    private static string HeadingToBold(string line)
    {
        var trimmed = line.Trim();
        if (!trimmed.StartsWith(HeadingMarker, StringComparison.Ordinal)) return line.TrimEnd();
        var heading = trimmed.TrimStart(HeadingMarker[0]).Trim();
        return heading.Length == 0 ? string.Empty : BoldMarker + heading + BoldMarker;
    }

    /// <summary>Returns the first candidate that is an absolute https URL, so cards never link to anything else.</summary>
    public static string? HttpsLink(params string?[] candidates) =>
        candidates.FirstOrDefault(c => Uri.TryCreate(c, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps);

    /// <summary>
    /// The standard card: a tinted header with the title, subtitle, and optional time in the viewer's own time zone; a fact list; optional markdown details; and link buttons.
    /// Facts and links with no value are left out. <paramref name="factColumns"/> splits the facts into that many side-by-side columns, filled top to bottom.
    /// <paramref name="linksInHeader"/> stacks the link buttons at the right of the header instead of at the foot of the card.
    /// </summary>
    public static AdaptiveCard Card(
        Tone tone,
        string title,
        string subtitle,
        IEnumerable<(CardFact Fact, string? Value)> facts,
        IEnumerable<(string Title, string? Url)> links,
        string? details = null,
        (string Label, DateTimeOffset? Value) when = default,
        int factColumns = 1,
        bool linksInHeader = false)
    {
        var buttons = Links(links);
        List<AdaptiveElement> body = [Header(tone, title, subtitle, when, linksInHeader ? buttons : []), Facts(facts, factColumns)];
        if (details is not null) body.Add(Details(details));

        return new AdaptiveCard
        {
            FallbackText = $"{title}: {subtitle}",
            Body = body,
            Actions = linksInHeader ? [] : buttons,
        };
    }

    /// <summary>
    /// The markdown details under a separator line: each line bold throughout, such as a heading from <see cref="MarkdownExcerpt"/>, stays in the default color as a
    /// label, and the text between is subtle gray.
    /// </summary>
    private static AdaptiveContainer Details(string details)
    {
        List<AdaptiveElement> blocks = [];
        List<string> text = [];
        foreach (var line in details.Split(LF))
        {
            if (!IsBoldLine(line))
            {
                text.Add(line);
                continue;
            }

            AddSubtleText(blocks, text);
            blocks.Add(new AdaptiveTextBlock(line.Trim()));
        }

        AddSubtleText(blocks, text);
        return new AdaptiveContainer(blocks) { Separator = true };
    }

    /// <summary>Adds the collected lines as one subtle text block, unless they are blank, and clears them.</summary>
    private static void AddSubtleText(List<AdaptiveElement> blocks, List<string> lines)
    {
        var text = string.Join(LF, lines).Trim();
        if (text.Length > 0) blocks.Add(new AdaptiveTextBlock(text) { IsSubtle = true });
        lines.Clear();
    }

    /// <summary>A line that is one bold run, such as <c>**Fix**</c>, with no other bold inside it.</summary>
    private static bool IsBoldLine(string line)
    {
        var trimmed = line.Trim();
        return trimmed.Length > BoldMarker.Length * 2
            && trimmed.StartsWith(BoldMarker, StringComparison.Ordinal)
            && trimmed.EndsWith(BoldMarker, StringComparison.Ordinal)
            && !trimmed[BoldMarker.Length..^BoldMarker.Length].Contains(BoldMarker, StringComparison.Ordinal);
    }

    /// <summary>
    /// One row per fact, label beside value, in one container, or in side-by-side columns when <paramref name="columns"/> is more than one and there are enough
    /// facts to split. Rows rather than a fact set, which cannot color its text; every row's symbol and name columns have the same widths, so names and values line up.
    /// </summary>
    private static AdaptiveElement Facts(IEnumerable<(CardFact Fact, string? Value)> facts, int columns)
    {
        (CardFact Fact, string Value)[] shown = [.. facts.Where(f => !string.IsNullOrWhiteSpace(f.Value)).Select(f => (f.Fact, f.Value!))];
        if (shown.Length == 0) return new AdaptiveContainer([]);

        var nameWidth = (shown.Max(f => new StringInfo(f.Fact.Name).LengthInTextElements) * FactLabelPixelsPerCharacter).ToString(CultureInfo.InvariantCulture) + PixelUnit;
        if (columns <= 1 || shown.Length == 1) return new AdaptiveContainer([.. shown.Select(f => FactRow(f.Fact, f.Value, nameWidth))]);

        var perColumn = (int)Math.Ceiling(shown.Length / (double)columns);
        return new AdaptiveColumnSet([.. shown.Chunk(perColumn).Select(chunk => new AdaptiveColumn([.. chunk.Select(f => FactRow(f.Fact, f.Value, nameWidth))], AdaptiveColumn.Stretch))]);
    }

    /// <summary>The bold symbol and name, each in its own column, and beside them the value, all in the fact's color.</summary>
    private static AdaptiveColumnSet FactRow(CardFact fact, string value, string nameWidth)
    {
        var isSubtle = fact.IsSubtle ? true : (bool?)null;
        return new(
        [
            new AdaptiveColumn(
                [new AdaptiveTextBlock(fact.Symbol) { Color = fact.Color, IsSubtle = isSubtle, Weight = BolderWeight, HorizontalAlignment = CenterAlignment }],
                FactSymbolColumnWidth),
            new AdaptiveColumn([new AdaptiveTextBlock(fact.Name) { Color = fact.Color, IsSubtle = isSubtle, Weight = BolderWeight }], nameWidth) { Spacing = NoSpacing },
            new AdaptiveColumn([new AdaptiveTextBlock(value) { Color = fact.Color, IsSubtle = isSubtle }], AdaptiveColumn.Stretch),
        ])
        {
            Spacing = NoSpacing,
        };
    }

    /// <summary>Link buttons; links with no value are left out.</summary>
    public static IReadOnlyList<AdaptiveOpenUrlAction> Links(IEnumerable<(string Title, string? Url)> links) =>
        [.. links.Where(l => l.Url is not null).Select(l => new AdaptiveOpenUrlAction(l.Title, l.Url!))];

    /// <summary>The tinted header with the title, subtitle, and optional time in the viewer's own time zone, and any <paramref name="links"/> stacked at its right.</summary>
    public static AdaptiveContainer Header(
        Tone tone, string title, string subtitle, (string Label, DateTimeOffset? Value) when = default, IReadOnlyList<AdaptiveOpenUrlAction>? links = null)
    {
        // On a custom background the subtitle and time follow the title color, since the theme's default text may not contrast with it.
        var detailColor = tone.BackgroundColor is null ? null : tone.TextColor;
        List<AdaptiveElement> headerItems =
        [
            new AdaptiveTextBlock($"{tone.Emoji} {title}") { Size = "Large", Weight = "Bolder", Color = tone.TextColor },
            new AdaptiveTextBlock(subtitle) { IsSubtle = true, Spacing = "None", Color = detailColor },
        ];
        if (when.Value is { } time)
        {
            headerItems.Add(new AdaptiveTextBlock($"{when.Label} {LocalDateTime(time)}") { IsSubtle = true, Spacing = "None", Color = detailColor });
        }

        IReadOnlyList<AdaptiveElement> items = links is { Count: > 0 }
            ?
            [
                new AdaptiveColumnSet(
                [
                    new AdaptiveColumn(headerItems, AdaptiveColumn.Stretch),
                    new AdaptiveColumn([.. links.Select(RightAlignedButton)], AdaptiveColumn.Auto) { VerticalContentAlignment = "Center" },
                ]),
            ]
            : headerItems;

        return new AdaptiveContainer(items, tone.ContainerStyle)
        {
            Bleed = true,
            BackgroundImage = tone.BackgroundColor is { } color ? new AdaptiveBackgroundImage(SolidColorImage.DataUri(color)) : null,
        };
    }

    /// <summary>One button in its own right-aligned row, since Teams lines up the buttons inside a button group from the left; rows sit close so the stack stays near the header text's height.</summary>
    private static AdaptiveColumnSet RightAlignedButton(AdaptiveOpenUrlAction link) =>
        new([new AdaptiveColumn([new AdaptiveActionSet([link])], AdaptiveColumn.Auto)]) { HorizontalAlignment = RightAlignment, Spacing = ButtonSpacing };
}
