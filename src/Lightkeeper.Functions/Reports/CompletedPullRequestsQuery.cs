using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Http;

namespace Lightkeeper.Functions.Reports;

/// <summary>Which completed pull requests a report covers: an organization, a project, and a period of completion times, from inclusive and to exclusive.</summary>
/// <param name="Team">Team whose sprints name each pull request's sprint; null for the project's default team.</param>
public sealed record CompletedPullRequestsQuery(string Organization, string Project, DateTimeOffset ClosedFrom, DateTimeOffset ClosedTo, string? Team = null)
{
    public const string OrganizationParameter = "organization";
    public const string ProjectParameter = "project";
    public const string FromParameter = "from";
    public const string ToParameter = "to";
    public const string TeamParameter = "team";

    /// <summary>A date with no time, read as midnight UTC.</summary>
    public const string DateFormat = "yyyy-MM-dd";

    private const DateTimeStyles UtcStyles = DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal;

    /// <summary>
    /// Reads the query string. <c>from</c> is required; <c>to</c> defaults to <paramref name="now"/>. A date with no time covers that whole day,
    /// so <c>to=2025-01-31</c> includes pull requests completed on January 31. A date-time without an offset is UTC.
    /// </summary>
    public static bool TryParse(IQueryCollection query, DateTimeOffset now, [NotNullWhen(true)] out CompletedPullRequestsQuery? result, [NotNullWhen(false)] out string? error)
    {
        result = null;
        var organization = query[OrganizationParameter].ToString().Trim();
        var project = query[ProjectParameter].ToString().Trim();
        var from = query[FromParameter].ToString().Trim();
        var to = query[ToParameter].ToString().Trim();
        var team = query[TeamParameter].ToString().Trim();

        error = organization.Length == 0 ? Missing(OrganizationParameter)
            : project.Length == 0 ? Missing(ProjectParameter)
            : from.Length == 0 ? Missing(FromParameter)
            : null;
        if (error is not null) return false;

        if (!TryParseTime(from, endOfDay: false, out var closedFrom))
        {
            error = Unreadable(FromParameter, from);
            return false;
        }

        var closedTo = now;
        if (to.Length > 0 && !TryParseTime(to, endOfDay: true, out closedTo))
        {
            error = Unreadable(ToParameter, to);
            return false;
        }

        if (closedFrom >= closedTo)
        {
            error = $"'{FromParameter}' must be before '{ToParameter}'.";
            return false;
        }

        result = new(organization, project, closedFrom, closedTo, team.Length == 0 ? null : team);
        return true;
    }

    /// <param name="endOfDay">A date with no time means the start of the next day, so the period includes that whole day.</param>
    private static bool TryParseTime(string value, bool endOfDay, out DateTimeOffset time)
    {
        if (DateOnly.TryParseExact(value, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            time = new DateTimeOffset((endOfDay ? date.AddDays(1) : date).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            return true;
        }

        return DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, UtcStyles, out time);
    }

    private static string Missing(string parameter) => $"Query parameter '{parameter}' is required.";

    private static string Unreadable(string parameter, string value) =>
        $"Query parameter '{parameter}' value '{value}' is not a date ({DateFormat}) or an ISO 8601 date-time.";
}
