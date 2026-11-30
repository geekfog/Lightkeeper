using Lightkeeper.Client.AzDo;

namespace Lightkeeper.Functions.Reports;

/// <summary>The report's JSON body: the period it covers and every pull request completed in it, each with its sprint and every reviewer's vote.</summary>
/// <param name="ClosedTo">End of the period, exclusive.</param>
/// <param name="Team">Team whose sprints were used; null for the project's default team.</param>
/// <param name="Truncated">Reading stopped at the most one report reads, so more pull requests may have completed in the period; narrow it and ask again.</param>
public sealed record CompletedPullRequestsReport(
    string Organization,
    string Project,
    DateTimeOffset ClosedFrom,
    DateTimeOffset ClosedTo,
    DateTimeOffset GeneratedUtc,
    int Count,
    bool Truncated,
    string? Team,
    IReadOnlyList<ReportedPullRequest> PullRequests)
{
    public static CompletedPullRequestsReport Create(CompletedPullRequestsQuery query, AzDoCompletedPullRequests completed, SprintCalendar sprints, DateTimeOffset generatedUtc) =>
        new(query.Organization, query.Project, query.ClosedFrom, query.ClosedTo, generatedUtc, completed.PullRequests.Count, completed.Truncated, query.Team,
            [.. completed.PullRequests.Select(pr => new ReportedPullRequest(pr, sprints.SprintAt(pr.Closed)))]);
}
