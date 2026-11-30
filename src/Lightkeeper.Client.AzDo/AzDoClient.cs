using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Mime;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Lightkeeper.Client.AzDo;

/// <summary>Calls the Azure DevOps REST API with basic authentication and a personal access token. Never logs the token.</summary>
public sealed partial class AzDoClient(HttpClient httpClient, IOptions<AzDoOptions> options, ILogger<AzDoClient> logger) : IAzDoClient
{
    /// <summary>Pull requests requested per page.</summary>
    internal const int PageSize = 100;

    /// <summary>Paging stops here, so a very long listing cannot hold up a notification.</summary>
    internal const int MaxPullRequests = 1000;

    /// <summary>Paging stops here, so one report cannot run past the time an HTTP caller waits for an answer.</summary>
    internal const int MaxCompletedPullRequests = 10000;

    /// <summary>Approved with suggestions is 5 and Approved is 10; waiting for author is -5 and rejected is -10.</summary>
    internal const int MinimumApprovingVote = 5;

    /// <summary>Thread statuses that mean the discussion is resolved; <c>active</c> and <c>pending</c> are not.</summary>
    private static readonly HashSet<string> ResolvedThreadStatuses = new(["fixed", "wontFix", "closed", "byDesign"], StringComparer.OrdinalIgnoreCase);

    private const string SystemCommentType = "system";

    /// <summary>The <c>mergeStatus</c> value for a merge that found conflicts.</summary>
    private const string ConflictsMergeStatus = "conflicts";
    private const string BasicScheme = "Basic";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<AzDoResult<IReadOnlyList<AzDoPullRequest>>> GetActivePullRequestsAsync(string organization, string project, CancellationToken cancellationToken)
    {
        var pages = await GetPagesAsync<GitPullRequest>(
            skip => AzDoUrls.ActivePullRequests(organization, project, skip, PageSize), MaxPullRequests, $"pull request listing for {organization}/{project}", cancellationToken);
        if (!pages.Succeeded) return new(pages.Status, StatusCode: pages.StatusCode);

        return new(AzDoResultStatus.Succeeded,
            [.. pages.Value!.Items.Select(pr => Map(organization, project, pr)).OrderBy(pr => pr.Created ?? DateTimeOffset.MaxValue).ThenBy(pr => pr.Id)]);
    }

    public async Task<AzDoResult<AzDoCompletedPullRequests>> GetCompletedPullRequestsAsync(
        string organization, string project, DateTimeOffset closedFrom, DateTimeOffset closedTo, CancellationToken cancellationToken)
    {
        var pages = await GetPagesAsync<GitPullRequest>(
            skip => AzDoUrls.CompletedPullRequests(organization, project, closedFrom, closedTo, skip, PageSize),
            MaxCompletedPullRequests,
            $"completed pull request listing for {organization}/{project}",
            cancellationToken);
        if (!pages.Succeeded) return new(pages.Status, StatusCode: pages.StatusCode);

        // Azure DevOps does not document whether its time bounds are inclusive, so the period is applied here too: from inclusive, to exclusive.
        AzDoCompletedPullRequest[] pullRequests =
        [
            .. pages.Value!.Items
                .Where(pr => pr.ClosedDate is not { } closed || (closed >= closedFrom && closed < closedTo))
                .Select(pr => MapCompleted(organization, project, pr))
                .OrderBy(pr => pr.Closed ?? DateTimeOffset.MaxValue)
                .ThenBy(pr => pr.Id),
        ];
        return new(AzDoResultStatus.Succeeded, new AzDoCompletedPullRequests(pullRequests, pages.Value.Truncated));
    }

    public async Task<AzDoResult<IReadOnlyList<AzDoSprint>>> GetSprintsAsync(string organization, string project, string? team, CancellationToken cancellationToken)
    {
        var iterations = await GetJsonAsync<ListResponse<TeamIteration>>(
            AzDoUrls.TeamIterations(organization, project, team), $"sprint listing for {organization}/{project}", cancellationToken);
        if (!iterations.Succeeded) return new(iterations.Status, StatusCode: iterations.StatusCode);

        return new(AzDoResultStatus.Succeeded,
            [.. (iterations.Value?.Value ?? []).Select(i => new AzDoSprint(i.Name ?? string.Empty, i.Path ?? string.Empty, Day(i.Attributes?.StartDate), Day(i.Attributes?.FinishDate)))]);
    }

    public async Task<AzDoResult<AzDoCommentCount>> GetCommentCountAsync(string organization, string project, AzDoPullRequest pullRequest, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(pullRequest.RepositoryId)) return new(AzDoResultStatus.Rejected);

        var threads = await GetJsonAsync<ListResponse<GitThread>>(
            AzDoUrls.PullRequestThreads(organization, project, pullRequest.RepositoryId, pullRequest.Id),
            $"comment threads of pull request {pullRequest.Id} in {organization}/{project}",
            cancellationToken);
        if (!threads.Succeeded) return new(threads.Status, StatusCode: threads.StatusCode);

        var discussions = (threads.Value?.Value ?? [])
            .Where(t => t.IsDeleted != true && (t.Comments ?? []).Any(c => c.IsDeleted != true && !SystemCommentType.Equals(c.CommentType, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        return new(AzDoResultStatus.Succeeded, new AzDoCommentCount(discussions.Count(t => t.Status is { } status && ResolvedThreadStatuses.Contains(status)), discussions.Count));
    }

    /// <summary>Follows full pages of a Git REST API listing until a short page, or until <paramref name="max"/> items, which marks the result truncated.</summary>
    private async Task<AzDoResult<Pages<T>>> GetPagesAsync<T>(Func<int, Uri> page, int max, string request, CancellationToken cancellationToken)
    {
        List<T> items = [];
        for (var skip = 0; skip < max; skip += PageSize)
        {
            var response = await GetJsonAsync<ListResponse<T>>(page(skip), request, cancellationToken);
            if (!response.Succeeded) return new(response.Status, StatusCode: response.StatusCode);

            var values = response.Value?.Value ?? [];
            items.AddRange(values);
            if (values.Count < PageSize) return new(AzDoResultStatus.Succeeded, new Pages<T>(items, Truncated: false));
        }

        return new(AzDoResultStatus.Succeeded, new Pages<T>(items, Truncated: true));
    }

    /// <summary>One authenticated GET. Failures are logged and returned as a status rather than thrown.</summary>
    /// <param name="request">Names the request in log messages.</param>
    private async Task<AzDoResult<T>> GetJsonAsync<T>(Uri uri, string request, CancellationToken cancellationToken)
    {
        if (!options.Value.IsConfigured)
        {
            LogNotConfigured(logger, AzDoOptions.SectionName, nameof(AzDoOptions.PersonalAccessToken));
            return new(AzDoResultStatus.NotConfigured);
        }

        try
        {
            using var message = new HttpRequestMessage(HttpMethod.Get, uri);
            message.Headers.Authorization = new AuthenticationHeaderValue(BasicScheme, Convert.ToBase64String(Encoding.ASCII.GetBytes(":" + options.Value.PersonalAccessToken)));
            using var response = await httpClient.SendAsync(message, cancellationToken);

            // A rejected token can come back as HTTP 203 with an HTML sign-in page, so only 200 with JSON counts.
            if (response.StatusCode != HttpStatusCode.OK || response.Content.Headers.ContentType?.MediaType != MediaTypeNames.Application.Json)
            {
                LogRejected(logger, request, (int)response.StatusCode);
                return new(AzDoResultStatus.Rejected, StatusCode: (int)response.StatusCode);
            }

            return new(AzDoResultStatus.Succeeded, await response.Content.ReadFromJsonAsync<T>(Json, cancellationToken));
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            LogTimedOut(logger, request, httpClient.Timeout);
            return new(AzDoResultStatus.TimedOut);
        }
        catch (HttpRequestException ex)
        {
            LogUnreachable(logger, request, ex.Message);
            return new(AzDoResultStatus.Unreachable);
        }
        catch (JsonException ex)
        {
            LogUnreadable(logger, request, ex.Message);
            return new(AzDoResultStatus.Rejected, StatusCode: (int)HttpStatusCode.OK);
        }
    }

    private static AzDoPullRequest Map(string organization, string project, GitPullRequest pr)
    {
        var repository = pr.Repository?.Name ?? string.Empty;
        var reviewers = pr.Reviewers ?? [];
        return new AzDoPullRequest(
            pr.PullRequestId,
            pr.Title ?? string.Empty,
            pr.IsDraft == true,
            repository,
            pr.Repository?.Id,
            pr.SourceRefName,
            pr.TargetRefName,
            pr.CreatedBy?.DisplayName,
            pr.CreationDate,
            AzDoUrls.PullRequestPage(organization, project, repository, pr.PullRequestId),
            [.. reviewers.Where(r => r.IsRequired == true && !string.IsNullOrWhiteSpace(r.DisplayName)).Select(r => Reviewer(r, reviewers))],
            ConflictsMergeStatus.Equals(pr.MergeStatus, StringComparison.OrdinalIgnoreCase));
    }

    private static AzDoCompletedPullRequest MapCompleted(string organization, string project, GitPullRequest pr)
    {
        var repository = pr.Repository?.Name ?? string.Empty;
        var reviewers = pr.Reviewers ?? [];
        return new AzDoCompletedPullRequest(
            pr.PullRequestId,
            pr.Title ?? string.Empty,
            repository,
            pr.SourceRefName is { } source ? AzDoRefs.BranchName(source) : null,
            pr.TargetRefName is { } target ? AzDoRefs.BranchName(target) : null,
            Identity(pr.CreatedBy),
            pr.CreationDate,
            pr.ClosedDate,
            AzDoUrls.PullRequestPage(organization, project, repository, pr.PullRequestId).AbsoluteUri,
            [.. reviewers.Select(r => new AzDoReviewerVote(
                Identity(r), r.Vote ?? 0, IsApproving(r) || ApprovedBy(r, reviewers).Any(), r.IsRequired == true, r.IsContainer == true, r.HasDeclined == true))]);
    }

    private static AzDoReviewer Reviewer(GitReviewer reviewer, IReadOnlyList<GitReviewer> all)
    {
        string[] approvedBy = [.. ApprovedBy(reviewer, all).Select(m => m.DisplayName).OfType<string>().Where(name => !string.IsNullOrWhiteSpace(name))];
        return new AzDoReviewer(reviewer.DisplayName!, reviewer.IsContainer == true, IsApproving(reviewer) || approvedBy.Length > 0, approvedBy);
    }

    private static bool IsApproving(GitReviewer reviewer) => reviewer.Vote >= MinimumApprovingVote;

    /// <summary>For a group, the members who approved on its behalf: a member's approval of a group shows on the member, whose <c>votedFor</c> names the group.</summary>
    private static IEnumerable<GitReviewer> ApprovedBy(GitReviewer reviewer, IReadOnlyList<GitReviewer> all) =>
        reviewer.IsContainer == true ? all.Where(m => IsApproving(m) && (m.VotedFor ?? []).Any(g => g.Id == reviewer.Id)) : [];

    private static AzDoIdentity? Identity(IdentityRef? identity) => identity is null ? null : new(identity.Id, identity.DisplayName, identity.UniqueName);

    private static AzDoIdentity Identity(GitReviewer reviewer) => new(reviewer.Id, reviewer.DisplayName, reviewer.UniqueName);

    private static DateOnly? Day(DateTimeOffset? date) => date is { } value ? DateOnly.FromDateTime(value.UtcDateTime) : null;

    private sealed record Pages<T>(IReadOnlyList<T> Items, bool Truncated);

    /// <summary>Git REST API list responses; only fields Lightkeeper uses are mapped.</summary>
    private sealed record ListResponse<T>(IReadOnlyList<T>? Value);

    private sealed record GitPullRequest(
        int PullRequestId,
        string? Title,
        bool? IsDraft,
        string? SourceRefName,
        string? TargetRefName,
        IdentityRef? CreatedBy,
        DateTimeOffset? CreationDate,
        GitRepositoryRef? Repository,
        IReadOnlyList<GitReviewer>? Reviewers,
        string? MergeStatus,
        DateTimeOffset? ClosedDate);

    private sealed record IdentityRef(string? Id, string? DisplayName, string? UniqueName);

    private sealed record GitReviewer(
        string? Id, string? DisplayName, string? UniqueName, int? Vote, bool? IsRequired, bool? IsContainer, bool? HasDeclined, IReadOnlyList<IdentityRef>? VotedFor);

    private sealed record GitRepositoryRef(string? Id, string? Name);

    private sealed record GitThread(string? Status, bool? IsDeleted, IReadOnlyList<GitComment>? Comments);

    private sealed record GitComment(string? CommentType, bool? IsDeleted);

    /// <summary>Work REST API team iteration; only fields Lightkeeper uses are mapped.</summary>
    private sealed record TeamIteration(string? Name, string? Path, TeamIterationAttributes? Attributes);

    private sealed record TeamIterationAttributes(DateTimeOffset? StartDate, DateTimeOffset? FinishDate);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Azure DevOps was not called: {Section}:{Setting} is empty.")]
    private static partial void LogNotConfigured(ILogger logger, string section, string setting);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Azure DevOps rejected the {Request} with HTTP {StatusCode}.")]
    private static partial void LogRejected(ILogger logger, string request, int statusCode);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Azure DevOps did not answer the {Request} within {Timeout}.")]
    private static partial void LogTimedOut(ILogger logger, string request, TimeSpan timeout);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Azure DevOps could not be reached for the {Request}: {Reason}")]
    private static partial void LogUnreachable(ILogger logger, string request, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Azure DevOps returned an unreadable {Request}: {Reason}")]
    private static partial void LogUnreadable(ILogger logger, string request, string reason);
}
