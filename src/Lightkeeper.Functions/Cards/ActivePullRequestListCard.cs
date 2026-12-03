using System.Globalization;
using Lightkeeper.Client.AzDo;
using Lightkeeper.Functions.Routing;

namespace Lightkeeper.Functions.Cards;

/// <summary>
/// What an <see cref="NotificationType.ActiveList"/> rule posts instead of the pull request card: the project's active pull requests that are not drafts,
/// the one being announced starred and first, then the others newest first, one block each, over as many cards as <see cref="RowsPerCard"/> needs.
/// Blocks rather than a table, so a card reads at any width.
/// </summary>
public static class ActivePullRequestListCard
{
    public const string ReviewButtonName = "Review PR";

    /// <summary>In front of a required reviewer who approved.</summary>
    public const string ApprovedMarker = CardSymbols.Check;

    /// <summary>In front of a required reviewer yet to approve.</summary>
    public const string PendingMarker = CardSymbols.Pending;

    /// <summary>In front of the date the pull request became ready for review.</summary>
    public const string ReadyMarker = CardSymbols.Calendar;

    /// <summary>In front of the repository and branches.</summary>
    public const string RepositoryMarker = CardSymbols.Branch;

    /// <summary>In place of the date and age of the pull request being announced, which has just become ready for review.</summary>
    public const string Now = "Now";

    /// <summary>When every comment thread is resolved, colored by <see cref="CommentsLine"/>.</summary>
    public const string ResolvedCommentsMarker = CardSymbols.Check;

    /// <summary>When any comment thread is unresolved, colored by <see cref="CommentsLine"/>.</summary>
    public const string UnresolvedCommentsMarker = CardSymbols.Cross;

    /// <summary>In front of the pull request being announced, alone: it has no <see cref="StatusMarker"/>.</summary>
    public const string AnnouncedMarker = CardSymbols.Star;

    /// <summary>In front of a pull request every required reviewer approved, so it only needs completing.</summary>
    public const string CompletionMarker = CardSymbols.Flag;

    /// <summary>In front of an overdue pull request (see <see cref="OverdueAfterBusinessDays"/>) that still needs an approval.</summary>
    public const string OverdueMarker = CardSymbols.Warning;

    /// <summary>In front of any other pull request that still needs an approval, other than the one being announced.</summary>
    public const string NeedsApprovalMarker = CardSymbols.Search;

    /// <summary>A pull request waiting more than this many business days (Monday to Friday) shows its age in red.</summary>
    public const int OverdueAfterBusinessDays = 2;

    public const string CommentsSuffix = " comments resolved";
    public const string ConflictsText = "Merge conflicts";
    public const string RequiredReviewersPrefix = "Required: ";

    /// <summary>Pull requests per card: about 70% of the Teams message size limit with every row at its largest, so each card is a comfortable read.</summary>
    public const int RowsPerCard = 8;

    /// <summary>Cards posted for one announcement at most; the last ends with a count of the pull requests left out.</summary>
    public const int MaxCards = 5;

    /// <summary>Each listed pull request also costs one comment thread lookup.</summary>
    public const int MaxListed = RowsPerCard * MaxCards;

    /// <summary>Longer titles end in an ellipsis, so a title fits one line beside its markers in a typical Teams width and bounds the card's size.</summary>
    public const int MaxTitleChars = 70;

    private const string ItemSeparator = " · ";

    /// <summary>
    /// In its own column in front of each line under a pull request's title, so a wrapped line stays indented past it; a rich text line cannot be a markdown
    /// list item and keep its colors.
    /// </summary>
    public const string ListBullet = "▸";
    private const string Space = " ";
    private const string AgeSeparator = ", ";
    private const string BranchArrow = " → ";
    private const string NameSeparator = ", ";

    /// <summary>
    /// The bullet is right-aligned in a column this wide, indenting it under the title, and its line starts right after with no column gap: the bullet
    /// character's own side spacing separates them. Column widths take exact pixels; gaps only take named sizes.
    /// </summary>
    private const string BulletColumnWidth = "18px";
    private const string BulletGap = "None";
    private const string OpenParenthesis = "(";
    private const string CloseParenthesis = ")";
    private const char GroupScopeSeparator = '\\';

    /// <summary>Unresolved comments, merge conflicts, and an overdue age.</summary>
    private static readonly string AlertColor = CardStyle.Failure.TextColor;


    /// <summary>Active pull requests worth reviewing, newest <see cref="ReadySince"/> first: drafts are left out.</summary>
    /// <param name="announcedAt">When each pull request was announced, by ID.</param>
    public static IReadOnlyList<AzDoPullRequest> Reviewable(IReadOnlyList<AzDoPullRequest> pullRequests, IReadOnlyDictionary<int, DateTimeOffset> announcedAt) =>
        [.. pullRequests.Where(pr => !pr.IsDraft).OrderByDescending(pr => ReadySince(pr, announcedAt) ?? DateTimeOffset.MinValue).ThenByDescending(pr => pr.Id)];

    /// <summary>
    /// When the pull request became ready for review: when it was announced, since a draft is announced only once published; otherwise, such as for one
    /// published before announcements were recorded, when it was created.
    /// </summary>
    public static DateTimeOffset? ReadySince(AzDoPullRequest pr, IReadOnlyDictionary<int, DateTimeOffset> announcedAt) =>
        announcedAt.TryGetValue(pr.Id, out var announced) ? announced : pr.Created;

    /// <summary>
    /// The rows the cards show, at most <see cref="MaxListed"/>: the announced pull request first, since it has only just become ready for review even when it
    /// was created earlier as a draft, then the others in <see cref="Reviewable"/> order.
    /// </summary>
    public static IReadOnlyList<AzDoPullRequest> Shown(IReadOnlyList<AzDoPullRequest> reviewable, string? announcedReference)
    {
        if (reviewable.FirstOrDefault(pr => IsAnnounced(pr, announcedReference)) is not { } announced) return [.. reviewable.Take(MaxListed)];
        return [announced, .. reviewable.Where(pr => pr != announced).Take(MaxListed - 1)];
    }

    /// <summary>
    /// The <see cref="Shown"/> rows split into cards of <see cref="RowsPerCard"/>, posted in order. Every card's header counts all reviewable pull requests and,
    /// when there is more than one card, which card it is; cards after the first, which do not list the announced pull request, have its
    /// <see cref="ReviewButtonName"/> button in the header.
    /// </summary>
    /// <param name="reviewable">From <see cref="Reviewable"/>.</param>
    /// <param name="comments">Comment counts by pull request ID; a pull request without one shows no comment line.</param>
    /// <param name="announcedAt">When each pull request was announced, by ID; see <see cref="ReadySince"/>.</param>
    /// <param name="now">What each pull request's age is measured to.</param>
    public static IReadOnlyList<AdaptiveCard> Create(
        NotificationSubject subject,
        IReadOnlyList<AzDoPullRequest> reviewable,
        IReadOnlyDictionary<int, AzDoCommentCount> comments,
        IReadOnlyDictionary<int, DateTimeOffset> announcedAt,
        DateTimeOffset now)
    {
        var reference = subject.Facts.Reference;
        var announced = reviewable.FirstOrDefault(pr => IsAnnounced(pr, reference));
        var shown = Shown(reviewable, reference);
        var subtitle = $"{PullRequestCardFormatter.ReadyForReview}: {reference} {(announced is null ? null : ShownTitle(announced))}".TrimEnd();
        var pages = shown.Chunk(RowsPerCard).DefaultIfEmpty([]).ToList();

        return [.. pages.Select((rows, index) =>
        {
            var title = Title(reviewable.Count, index + 1, pages.Count);
            var links = index > 0 && announced is not null ? [ReviewButton(announced)] : (IReadOnlyList<AdaptiveOpenUrlAction>)[];
            List<AdaptiveElement> body =
            [
                CardStyle.Header(CardStyle.Review, title, subtitle, links: links),
                .. rows.Select((pr, row) => Block(pr, comments.GetValueOrDefault(pr.Id), ReadySince(pr, announcedAt), pr == announced, now, isFirst: row == 0)),
            ];
            if (index == pages.Count - 1 && reviewable.Count > shown.Count)
            {
                body.Add(new AdaptiveTextBlock(string.Create(CultureInfo.InvariantCulture, $"…and {reviewable.Count - shown.Count} more")) { IsSubtle = true });
            }

            return new AdaptiveCard { FallbackText = $"{title}: {subtitle}", Body = body };
        })];
    }

    /// <summary>Such as <c>15 active pull requests (1 of 2)</c>; no card number when there is only one card.</summary>
    internal static string Title(int count, int card = 1, int cards = 1)
    {
        var total = count == 1 ? "1 active pull request" : string.Create(CultureInfo.InvariantCulture, $"{count} active pull requests");
        return cards == 1 ? total : string.Create(CultureInfo.InvariantCulture, $"{total} ({card} of {cards})");
    }

    private static AdaptiveOpenUrlAction ReviewButton(AzDoPullRequest pr) => new(ReviewButtonName, pr.WebUrl.AbsoluteUri);

    /// <summary>
    /// Resolved out of total comment threads, such as <c>✔ 2/2 comments resolved</c> in green when all are resolved, or <c>✘ 1/3 comments resolved</c> in red otherwise, then
    /// <see cref="ConflictsText"/> in red when the pull request has merge conflicts; null when there is neither.
    /// </summary>
    /// <param name="count">Null or zero total shows no comment count.</param>
    internal static AdaptiveColumnSet? CommentsLine(AzDoCommentCount? count, bool hasConflicts)
    {
        AdaptiveTextRun? comments = null;
        if (count is { Total: > 0 })
        {
            var allResolved = count.Resolved == count.Total;
            var marker = allResolved ? ResolvedCommentsMarker : UnresolvedCommentsMarker;
            comments = Value(string.Create(CultureInfo.InvariantCulture, $"{marker} {count.Resolved}/{count.Total}{CommentsSuffix}"),
                allResolved ? CardStyle.Success.TextColor : AlertColor);
        }

        List<AdaptiveTextRun> runs = [.. Interleave(ItemSeparator, comments, hasConflicts ? Value(ConflictsText, AlertColor) : null)];
        return runs.Count == 0 ? null : Line(runs);
    }

    /// <summary>
    /// Such as <c>✔ Code Reviewers (Jamal Hartnett)</c> for a group a member approved for, or <c>◷ Jamal Hartnett</c> for a user yet to approve;
    /// approved names in the default color, and pending names, parentheses, and commas subtle like the <see cref="RequiredReviewersPrefix"/> label.
    /// </summary>
    internal static IReadOnlyList<AdaptiveTextRun> Reviewer(AzDoReviewer reviewer)
    {
        var name = reviewer.IsGroup ? reviewer.Name[(reviewer.Name.LastIndexOf(GroupScopeSeparator) + 1)..] : reviewer.Name;
        if (!reviewer.Approved) return [Punctuation($"{PendingMarker} {name}")];

        var approved = Value($"{ApprovedMarker} {name}");
        if (reviewer.ApprovedBy.Count == 0) return [approved];
        return [approved, Punctuation(Space + OpenParenthesis), .. Interleave(NameSeparator, reviewer.ApprovedBy.Select(by => Value(by))), Punctuation(CloseParenthesis)];
    }

    /// <summary><see cref="RequiredReviewersPrefix"/>, then each <see cref="Reviewer"/> separated by commas, with the label and commas subtle.</summary>
    internal static AdaptiveColumnSet RequiredReviewersLine(IReadOnlyList<AzDoReviewer> reviewers) =>
        Line([Punctuation(RequiredReviewersPrefix), .. reviewers.SelectMany((r, i) => i == 0 ? Reviewer(r) : [Punctuation(NameSeparator), .. Reviewer(r)])]);

    /// <summary>Whole calendar years, months, and days from ready for review to now, and the business days between, counted in UTC.</summary>
    internal readonly record struct Age(int Years, int Months, int Days, int TotalDays, int BusinessDays)
    {
        public bool IsOverdue => BusinessDays > OverdueAfterBusinessDays;

        /// <summary>
        /// Nonzero parts with capital <c>Y</c> and <c>M</c> so months never read as minutes, such as <c>1Y, 2M, 3d</c>, <c>7M</c>, <c>6M, 30d</c>, or <c>3d</c>;
        /// empty when ready the same day.
        /// </summary>
        public override string ToString()
        {
            var parts = new[] { (Years, "Y"), (Months, "M"), (Days, "d") }.Where(p => p.Item1 > 0).Select(p => string.Create(CultureInfo.InvariantCulture, $"{p.Item1}{p.Item2}"));
            return string.Join(AgeSeparator, parts);
        }
    }

    internal static Age AgeOf(DateTimeOffset since, DateTimeOffset now)
    {
        var from = DateOnly.FromDateTime(since.UtcDateTime);
        var to = DateOnly.FromDateTime(now.UtcDateTime);
        if (to < from) to = from;

        const int MonthsPerYear = 12;
        var months = ((to.Year - from.Year) * MonthsPerYear) + to.Month - from.Month;
        if (from.AddMonths(months) > to) months--;
        var days = to.DayNumber - from.AddMonths(months).DayNumber;
        return new Age(months / MonthsPerYear, months % MonthsPerYear, days, to.DayNumber - from.DayNumber, BusinessDaysAfter(from, to));
    }

    /// <summary>Weekdays after <paramref name="from"/> up to and including <paramref name="to"/>, so Friday to Monday is one.</summary>
    private static int BusinessDaysAfter(DateOnly from, DateOnly to)
    {
        const int DaysPerWeek = 7;
        const int WeekdaysPerWeek = 5;
        var total = to.DayNumber - from.DayNumber;
        var count = total / DaysPerWeek * WeekdaysPerWeek;
        for (var day = from.AddDays(total / DaysPerWeek * DaysPerWeek + 1); day <= to; day = day.AddDays(1))
        {
            if (day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)) count++;
        }

        return count;
    }

    /// <summary>Has at least one required reviewer and every one approved; with none, the approvals still needed are unknown.</summary>
    internal static bool IsApproved(AzDoPullRequest pr) => pr.RequiredReviewers.Count > 0 && pr.RequiredReviewers.All(r => r.Approved);

    /// <summary>
    /// What the pull request is waiting for: nothing for the one being announced, which <see cref="AnnouncedMarker"/> alone marks; otherwise
    /// <see cref="CompletionMarker"/> when approved, <see cref="OverdueMarker"/> when overdue, and <see cref="NeedsApprovalMarker"/> when not.
    /// </summary>
    /// <param name="age">Null when not measured, as for the one being announced.</param>
    internal static string? StatusMarker(AzDoPullRequest pr, bool isAnnounced, Age? age) =>
        isAnnounced ? null
        : IsApproved(pr) ? CompletionMarker
        : age is { IsOverdue: true } ? OverdueMarker
        : NeedsApprovalMarker;

    private static bool IsAnnounced(AzDoPullRequest pr, string? reference) => PullRequestCardFormatter.Reference(pr.Id) == reference;

    /// <summary>
    /// One pull request, prefixed by <see cref="AnnouncedMarker"/> when it is the one being announced, otherwise its <see cref="StatusMarker"/>: its number and linked
    /// title across the full width; under it, author, the date it became ready for review (each viewer's own time zone) and age, repository, and branches,
    /// then its comment count and merge conflicts, and required reviewers, when it has any, with a <see cref="ReviewButtonName"/> button to their right.
    /// </summary>
    /// <param name="isFirst">The first block on a card has no separator line above it, since the header already sets it apart.</param>
    private static AdaptiveContainer Block(AzDoPullRequest pr, AzDoCommentCount? comments, DateTimeOffset? readySince, bool isAnnounced, DateTimeOffset now, bool isFirst)
    {
        Age? age = !isAnnounced && readySince is { } ready ? AgeOf(ready, now) : null;
        var marker = StatusMarker(pr, isAnnounced, age) ?? AnnouncedMarker;
        var title = new AdaptiveTextBlock($"{marker} **{PullRequestCardFormatter.Reference(pr.Id)}** [{LinkText(ShownTitle(pr))}]({pr.WebUrl.AbsoluteUri})");
        List<AdaptiveElement> details = [FactsLine(pr, readySince, isAnnounced, age)];
        if (CommentsLine(comments, pr.HasConflicts) is { } commentLine) details.Add(commentLine);
        if (pr.RequiredReviewers.Count > 0) details.Add(RequiredReviewersLine(pr.RequiredReviewers));

        var review = new AdaptiveColumn([new AdaptiveActionSet([ReviewButton(pr)])], AdaptiveColumn.Auto)
        {
            VerticalContentAlignment = "Top",
        };
        return new AdaptiveContainer([title, new AdaptiveColumnSet([new AdaptiveColumn(details, AdaptiveColumn.Stretch), review]) { Spacing = "None" }])
        {
            Separator = isFirst ? null : true,
        };
    }

    /// <summary>
    /// One wrapping line, such as <c>👤 Josh Jung 📅 Fri, Apr 24, 2026 (7M) ⎇ repo · source → target</c>: the author in <see cref="CardStyle.PersonColor"/>,
    /// the date and age in <see cref="CardStyle.TimeColor"/> (the age in red when overdue), the repository and branches in <see cref="CardStyle.RepositoryColor"/>, and the dot,
    /// parentheses, and arrow subtle. Only spaces separate the author, date, and repository, since their colors already set them apart.
    /// The pull request being announced shows <c>📅 Now</c> with no age; one ready since earlier the same day shows its date with no age.
    /// </summary>
    /// <param name="age">From <see cref="Block"/>; null for the one being announced.</param>
    private static AdaptiveColumnSet FactsLine(AzDoPullRequest pr, DateTimeOffset? readySince, bool isAnnounced, Age? age)
    {
        var when = isAnnounced ? Now : readySince is { } date ? CardStyle.LocalDate(date) : null;
        List<AdaptiveTextRun> ready = when is null ? [] : [Value($"{ReadyMarker} {when}", CardStyle.TimeColor)];
        if (age is { TotalDays: > 0 } shownAge)
        {
            ready.AddRange([Punctuation(Space + OpenParenthesis), Value(shownAge.ToString(), shownAge.IsOverdue ? AlertColor : CardStyle.TimeColor), Punctuation(CloseParenthesis)]);
        }

        IReadOnlyList<AdaptiveTextRun> branches =
            [.. Interleave(BranchArrow, new[] { pr.SourceRefName, pr.TargetRefName }.OfType<string>().Select(b => Value(AzDoRefs.BranchName(b), CardStyle.RepositoryColor)))];
        return Line(Interleave(
            Space,
            pr.Author is { } author ? [Value($"{CardSymbols.Person} {author}", CardStyle.PersonColor)] : [],
            ready,
            [.. Interleave(ItemSeparator, [Value($"{RepositoryMarker} {pr.Repository}", CardStyle.RepositoryColor)], branches)]));
    }

    /// <summary>A value in <paramref name="color"/>, or the default color when null.</summary>
    private static AdaptiveTextRun Value(string text, string? color = null) => new(text) { Color = color };

    /// <summary>Labels, separators, and parentheses, subtle so the values stand out.</summary>
    private static AdaptiveTextRun Punctuation(string text) => new(text) { IsSubtle = true };

    /// <summary>The values that are present, with a subtle <paramref name="separator"/> between each.</summary>
    private static IEnumerable<AdaptiveTextRun> Interleave(string separator, params IEnumerable<AdaptiveTextRun?> values) =>
        Interleave(separator, values.OfType<AdaptiveTextRun>().Select(value => (IReadOnlyList<AdaptiveTextRun>)[value]));

    /// <summary>The groups that have runs, with a subtle <paramref name="separator"/> between each.</summary>
    private static IEnumerable<AdaptiveTextRun> Interleave(string separator, params IEnumerable<IReadOnlyList<AdaptiveTextRun>> groups) =>
        groups.Where(group => group.Count > 0).SelectMany((group, i) => i == 0 ? group : group.Prepend(Punctuation(separator)));

    /// <summary>
    /// One detail line under the title: a subtle <see cref="ListBullet"/> indented in its own narrow column, so the runs wrap indented past it. Neighboring runs
    /// formatted alike are merged, since each run adds to the card's size.
    /// </summary>
    private static AdaptiveColumnSet Line(IEnumerable<AdaptiveTextRun> runs)
    {
        List<AdaptiveTextRun> merged = [];
        foreach (var run in runs)
        {
            if (merged is [.., var last] && last with { Text = run.Text } == run) merged[^1] = last with { Text = last.Text + run.Text };
            else merged.Add(run);
        }

        return new AdaptiveColumnSet(
        [
            new AdaptiveColumn([new AdaptiveTextBlock(ListBullet) { IsSubtle = true, HorizontalAlignment = CardStyle.RightAlignment }], BulletColumnWidth),
            new AdaptiveColumn([new AdaptiveRichTextBlock(merged)], AdaptiveColumn.Stretch) { Spacing = BulletGap },
        ])
        {
            Spacing = "None",
        };
    }

    /// <summary>The title cut to <see cref="MaxTitleChars"/>, wherever the card shows it.</summary>
    internal static string ShownTitle(AzDoPullRequest pr) => CardStyle.Truncate(pr.Title, MaxTitleChars);

    /// <summary>Square brackets would end the link text early.</summary>
    private static string LinkText(string title) => title.Replace('[', '(').Replace(']', ')');
}
