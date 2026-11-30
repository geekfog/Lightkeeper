using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;
using Lightkeeper.Functions.Reports;

namespace Lightkeeper.Functions.Tests.Reports;

public sealed class CompletedPullRequestsQueryTests
{
    private static readonly DateTimeOffset Now = new(2025, 9, 15, 12, 30, 0, TimeSpan.Zero);

    [Fact]
    public void Dates_cover_whole_days_from_start_of_from_to_end_of_to()
    {
        var query = Parse(("organization", " fabrikam "), ("project", "Fabrikam Fiber"), ("from", "2025-01-01"), ("to", "2025-01-31"));

        Assert.Equal(new CompletedPullRequestsQuery("fabrikam", "Fabrikam Fiber", Utc(2025, 1, 1), Utc(2025, 2, 1)), query);
    }

    [Fact]
    public void Team_is_optional()
    {
        Assert.Null(Parse(("organization", "o"), ("project", "p"), ("from", "2025-01-01"))!.Team);
        Assert.Equal("DC2 Dev Team", Parse(("organization", "o"), ("project", "p"), ("from", "2025-01-01"), ("team", " DC2 Dev Team "))!.Team);
    }

    [Fact]
    public void Missing_to_runs_until_now() =>
        Assert.Equal(Now, Parse(("organization", "o"), ("project", "p"), ("from", "2025-01-01"))!.ClosedTo);

    [Fact]
    public void Date_times_are_used_as_given_and_read_as_utc_without_an_offset()
    {
        var query = Parse(("organization", "o"), ("project", "p"), ("from", "2025-01-01T08:00:00"), ("to", "2025-01-02T08:00:00-05:00"));

        Assert.Equal(new DateTimeOffset(2025, 1, 1, 8, 0, 0, TimeSpan.Zero), query!.ClosedFrom);
        Assert.Equal(new DateTimeOffset(2025, 1, 2, 13, 0, 0, TimeSpan.Zero), query.ClosedTo);
    }

    [Theory]
    [InlineData(null, "p", "2025-01-01", null, "'organization' is required")]
    [InlineData("o", " ", "2025-01-01", null, "'project' is required")]
    [InlineData("o", "p", null, null, "'from' is required")]
    [InlineData("o", "p", "January", null, "'from' value 'January'")]
    [InlineData("o", "p", "2025-01-01", "soon", "'to' value 'soon'")]
    [InlineData("o", "p", "2025-02-01", "2025-01-01", "must be before")]
    [InlineData("o", "p", "2030-01-01", null, "must be before")]
    public void Incomplete_or_unreadable_query_names_the_problem(string? organization, string? project, string? from, string? to, string expected)
    {
        var parsed = CompletedPullRequestsQuery.TryParse(Query(("organization", organization), ("project", project), ("from", from), ("to", to)), Now, out _, out var error);

        Assert.False(parsed);
        Assert.Contains(expected, error, StringComparison.Ordinal);
    }

    private static DateTimeOffset Utc(int year, int month, int day) => new(year, month, day, 0, 0, 0, TimeSpan.Zero);

    private static CompletedPullRequestsQuery? Parse(params (string Name, string? Value)[] values)
    {
        Assert.True(CompletedPullRequestsQuery.TryParse(Query(values), Now, out var query, out var error), error);
        return query;
    }

    private static QueryCollection Query(params (string Name, string? Value)[] values) =>
        new(values.Where(v => v.Value is not null).ToDictionary(v => v.Name, v => new StringValues(v.Value)));
}
