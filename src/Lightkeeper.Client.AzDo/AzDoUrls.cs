using System.Globalization;

namespace Lightkeeper.Client.AzDo;

/// <summary>Azure DevOps Services addresses: REST endpoints and the web pages they correspond to.</summary>
public static class AzDoUrls
{
    public const string ServicesHost = "dev.azure.com";
    public const string ApiVersion = "7.1";

    public static readonly Uri ServicesBaseUrl = new($"https://{ServicesHost}/");

    public static Uri Project(string organization, string project) => new(ServicesBaseUrl, $"{Segment(organization)}/{Segment(project)}/");

    public static Uri PullRequestPage(string organization, string project, string repository, int pullRequestId) =>
        new(Project(organization, project), string.Create(CultureInfo.InvariantCulture, $"_git/{Segment(repository)}/pullrequest/{pullRequestId}"));

    /// <summary>The UTC form Azure DevOps search criteria dates are sent in.</summary>
    private const string SearchTimeFormat = "yyyy-MM-dd'T'HH:mm:ss'Z'";

    /// <summary>Git REST API "Pull Requests - Get Pull Requests By Project", filtered to active pull requests, one page at a time.</summary>
    internal static Uri ActivePullRequests(string organization, string project, int skip, int top) =>
        PullRequestSearch(organization, project, "searchCriteria.status=active", skip, top);

    /// <summary>Git REST API "Pull Requests - Get Pull Requests By Project", filtered to pull requests completed between two times, one page at a time.</summary>
    internal static Uri CompletedPullRequests(string organization, string project, DateTimeOffset closedFrom, DateTimeOffset closedTo, int skip, int top) =>
        PullRequestSearch(organization, project,
            $"searchCriteria.status=completed&searchCriteria.queryTimeRangeType=closed&searchCriteria.minTime={SearchTime(closedFrom)}&searchCriteria.maxTime={SearchTime(closedTo)}",
            skip, top);

    /// <summary>Git REST API "Pull Request Threads - List".</summary>
    internal static Uri PullRequestThreads(string organization, string project, string repositoryId, int pullRequestId) =>
        new(Project(organization, project),
            string.Create(CultureInfo.InvariantCulture, $"_apis/git/repositories/{Segment(repositoryId)}/pullRequests/{pullRequestId}/threads?api-version={ApiVersion}"));

    /// <summary>Work REST API "Iterations - List" for a team; with no team, the project's default team.</summary>
    internal static Uri TeamIterations(string organization, string project, string? team) =>
        new(Project(organization, project), $"{(string.IsNullOrWhiteSpace(team) ? string.Empty : Segment(team) + "/")}_apis/work/teamsettings/iterations?api-version={ApiVersion}");

    private static Uri PullRequestSearch(string organization, string project, string criteria, int skip, int top) =>
        new(Project(organization, project), string.Create(CultureInfo.InvariantCulture, $"_apis/git/pullrequests?{criteria}&$top={top}&$skip={skip}&api-version={ApiVersion}"));

    private static string SearchTime(DateTimeOffset time) => Uri.EscapeDataString(time.UtcDateTime.ToString(SearchTimeFormat, CultureInfo.InvariantCulture));

    private static string Segment(string value) => Uri.EscapeDataString(value.Trim());
}
