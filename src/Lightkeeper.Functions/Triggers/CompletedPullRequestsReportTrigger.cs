using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using Lightkeeper.Client.AzDo;
using Lightkeeper.Functions.Diagnostics;
using Lightkeeper.Functions.Reports;

namespace Lightkeeper.Functions.Triggers;

/// <summary>Answers a GET with every pull request completed in a period and the sprint it was completed in, for reporting tools such as Power BI. Callers authenticate with a function key.</summary>
public sealed partial class CompletedPullRequestsReportTrigger(IAzDoClient azDo, TimeProvider timeProvider, ILogger<CompletedPullRequestsReportTrigger> logger)
{
    public const string FunctionName = "CompletedPullRequestsReport";
    public const string Route = "reports/completed-pull-requests";
    public const string InvalidQueryOutcome = "InvalidQuery";

    [Function(FunctionName)]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Function, "get", Route = Route)] HttpRequest request,
        FunctionContext context,
        CancellationToken cancellationToken)
    {
        var correlationId = CorrelationId.Apply(request, context.InvocationId);
        using var scope = logger.BeginScope(new Dictionary<string, object> { [CorrelationId.LogScopeKey] = correlationId });

        var now = timeProvider.GetUtcNow();
        if (!CompletedPullRequestsQuery.TryParse(request.Query, now, out var query, out var error))
        {
            return new ObjectResult(new FunctionResponse(InvalidQueryOutcome, error, correlationId)) { StatusCode = StatusCodes.Status400BadRequest };
        }

        var pullRequestsCall = azDo.GetCompletedPullRequestsAsync(query.Organization, query.Project, query.ClosedFrom, query.ClosedTo, cancellationToken);
        var sprintsCall = azDo.GetSprintsAsync(query.Organization, query.Project, query.Team, cancellationToken);
        var (pullRequests, sprints) = (await pullRequestsCall, await sprintsCall);
        if (!pullRequests.Succeeded) return Failure(pullRequests, correlationId);
        if (!sprints.Succeeded) return Failure(sprints, correlationId);

        var report = CompletedPullRequestsReport.Create(query, pullRequests.Value!, new SprintCalendar(sprints.Value!), now);
        LogReported(logger, report.Count, query.Organization, query.Project, query.ClosedFrom, query.ClosedTo, report.Truncated);
        return new OkObjectResult(report);
    }

    internal static int ToStatusCode(AzDoResultStatus status) => status switch
    {
        AzDoResultStatus.Succeeded => StatusCodes.Status200OK,
        AzDoResultStatus.NotConfigured => StatusCodes.Status500InternalServerError,
        AzDoResultStatus.TimedOut => StatusCodes.Status504GatewayTimeout,
        _ => StatusCodes.Status502BadGateway,
    };

    private static ObjectResult Failure<T>(AzDoResult<T> result, string correlationId) =>
        new(new FunctionResponse(result.Status.ToString(), FailureDetail(result), correlationId)) { StatusCode = ToStatusCode(result.Status) };

    private static string FailureDetail<T>(AzDoResult<T> result) => result.Status switch
    {
        AzDoResultStatus.NotConfigured => $"{AzDoOptions.SectionName}:{nameof(AzDoOptions.PersonalAccessToken)} is not set.",
        AzDoResultStatus.Rejected => $"Azure DevOps refused the request with HTTP {result.StatusCode}. Check the organization, the project, and the token's access to them.",
        AzDoResultStatus.TimedOut => "Azure DevOps did not answer in time.",
        _ => "Azure DevOps could not be reached.",
    };

    [LoggerMessage(Level = LogLevel.Information, Message = "Reported {Count} pull requests completed in {Organization}/{Project} from {ClosedFrom} to {ClosedTo} (truncated: {Truncated}).")]
    private static partial void LogReported(ILogger logger, int count, string organization, string project, DateTimeOffset closedFrom, DateTimeOffset closedTo, bool truncated);
}
