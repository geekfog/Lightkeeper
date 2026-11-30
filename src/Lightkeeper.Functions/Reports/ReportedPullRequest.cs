using Lightkeeper.Client.AzDo;

namespace Lightkeeper.Functions.Reports;

/// <summary>A completed pull request as the report lists it: everything Azure DevOps returned, plus the sprint it was completed in.</summary>
public sealed record ReportedPullRequest : AzDoCompletedPullRequest
{
    public ReportedPullRequest(AzDoCompletedPullRequest pullRequest, string? sprint) : base(pullRequest) => Sprint = sprint;

    /// <summary>Name of the team sprint the pull request was completed in; see <see cref="SprintCalendar.SprintAt"/>.</summary>
    public string? Sprint { get; }
}
