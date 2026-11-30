namespace Lightkeeper.Client.AzDo;

/// <summary>Azure DevOps REST calls Lightkeeper makes with the personal access token in <see cref="AzDoOptions"/>.</summary>
public interface IAzDoClient
{
    /// <summary>Every active pull request in the project, drafts included, oldest first.</summary>
    Task<AzDoResult<IReadOnlyList<AzDoPullRequest>>> GetActivePullRequestsAsync(string organization, string project, CancellationToken cancellationToken);

    /// <summary>How many of a pull request's comment threads are resolved, out of all of them; system messages such as pushes and votes are not counted.</summary>
    Task<AzDoResult<AzDoCommentCount>> GetCommentCountAsync(string organization, string project, AzDoPullRequest pullRequest, CancellationToken cancellationToken);

    /// <summary>Every pull request in the project completed at or after <paramref name="closedFrom"/> and before <paramref name="closedTo"/>, oldest completion first, with every reviewer's vote.</summary>
    Task<AzDoResult<AzDoCompletedPullRequests>> GetCompletedPullRequestsAsync(
        string organization, string project, DateTimeOffset closedFrom, DateTimeOffset closedTo, CancellationToken cancellationToken);

    /// <summary>Every sprint of a team, as its sprint settings list them; with no <paramref name="team"/>, the project's default team.</summary>
    Task<AzDoResult<IReadOnlyList<AzDoSprint>>> GetSprintsAsync(string organization, string project, string? team, CancellationToken cancellationToken);
}

public enum AzDoResultStatus
{
    Succeeded,

    /// <summary>No personal access token is set, so no call was made.</summary>
    NotConfigured,

    /// <summary>Azure DevOps answered with anything other than HTTP 200 and readable JSON, such as a sign-in page for a rejected token.</summary>
    Rejected,
    TimedOut,
    Unreachable,
}

/// <param name="StatusCode">HTTP status Azure DevOps returned, when it answered.</param>
public sealed record AzDoResult<T>(AzDoResultStatus Status, T? Value = default, int? StatusCode = null)
{
    public bool Succeeded => Status == AzDoResultStatus.Succeeded;
}

/// <summary>An active pull request as listed for a project.</summary>
/// <param name="RepositoryId">The repository's ID, which the comment thread API needs.</param>
/// <param name="SourceRefName">Full ref name, such as <c>refs/heads/feature/x</c>.</param>
/// <param name="RequiredReviewers">Reviewers that must approve, in the order Azure DevOps lists them.</param>
/// <param name="HasConflicts">The last merge attempt found conflicts with the target branch.</param>
public sealed record AzDoPullRequest(
    int Id,
    string Title,
    bool IsDraft,
    string Repository,
    string? RepositoryId,
    string? SourceRefName,
    string? TargetRefName,
    string? Author,
    DateTimeOffset? Created,
    Uri WebUrl,
    IReadOnlyList<AzDoReviewer> RequiredReviewers,
    bool HasConflicts = false);

/// <param name="Name">A user or a group, such as <c>[Project]\Code Reviewers</c>.</param>
/// <param name="Approved">Voted Approved or Approved with suggestions, directly or through a member voting for the group.</param>
/// <param name="ApprovedBy">For a group, the members who approved on its behalf; empty otherwise.</param>
public sealed record AzDoReviewer(string Name, bool IsGroup, bool Approved, IReadOnlyList<string> ApprovedBy);

public sealed record AzDoCommentCount(int Resolved, int Total);

/// <param name="Truncated">Listing stopped at the maximum Lightkeeper reads, so more pull requests may have been completed in the period.</param>
public sealed record AzDoCompletedPullRequests(IReadOnlyList<AzDoCompletedPullRequest> PullRequests, bool Truncated);

/// <summary>A completed pull request with everyone who was asked to review it.</summary>
/// <param name="SourceBranch">Branch name without <c>refs/heads/</c>, such as <c>feature/x</c>.</param>
/// <param name="TargetBranch">Branch name without <c>refs/heads/</c>, such as <c>release/2025.01.00</c>.</param>
/// <param name="WebUrl">The pull request page, escaped so it can be used as a link as is.</param>
/// <param name="Reviewers">Every reviewer, required or optional, users and groups, in the order Azure DevOps lists them.</param>
public record AzDoCompletedPullRequest(
    int Id,
    string Title,
    string Repository,
    string? SourceBranch,
    string? TargetBranch,
    AzDoIdentity? CreatedBy,
    DateTimeOffset? Created,
    DateTimeOffset? Closed,
    string WebUrl,
    IReadOnlyList<AzDoReviewerVote> Reviewers);

/// <summary>A team sprint. Azure DevOps stores its dates without a time; a sprint without both dates has no schedule.</summary>
/// <param name="Path">Iteration path, such as <c>Fabrikam Fiber\Sprint 5</c>.</param>
/// <param name="Finish">Last day of the sprint, inclusive.</param>
public sealed record AzDoSprint(string Name, string Path, DateOnly? Start, DateOnly? Finish);

/// <param name="UniqueName">Sign-in name, usually an email address for a user.</param>
public sealed record AzDoIdentity(string? Id, string? DisplayName, string? UniqueName);

/// <param name="Vote">10 approved, 5 approved with suggestions, 0 no vote, -5 waiting for author, -10 rejected.</param>
/// <param name="Approved">Voted Approved or Approved with suggestions, directly or, for a group, through a member voting for it.</param>
/// <param name="HasDeclined">Declined to review.</param>
public sealed record AzDoReviewerVote(AzDoIdentity Identity, int Vote, bool Approved, bool IsRequired, bool IsGroup, bool HasDeclined);
