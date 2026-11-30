using System.Text.Json;
using Lightkeeper.Client.AzDo;
using Lightkeeper.Functions.Reports;

namespace Lightkeeper.Functions.Tests.Reports;

public sealed class SprintCalendarTests
{
    private static readonly SprintCalendar Calendar = new(
    [
        Sprint("Sprint 4", "2025-09-08", "2025-09-28"),
        Sprint("Sprint 5", "2025-09-29", "2025-10-12"),
        Sprint("non-eng Sprint 5", "2025-10-05", "2025-10-11"),
        Sprint("Sprint 6", "2025-10-13", "2025-10-26"),
        new AzDoSprint("Backlog", @"P\Backlog", null, null),
    ]);

    [Theory]
    [InlineData("2025-09-08T00:00:00Z", "Sprint 4")]
    [InlineData("2025-09-28T23:59:59Z", "Sprint 4")]
    [InlineData("2025-10-07T12:00:00Z", "Sprint 5")]
    [InlineData("2025-10-13T01:00:00-05:00", "Sprint 6")]
    public void Day_inside_a_sprint_names_it_and_overlaps_go_to_the_earliest_start(string closed, string expected) =>
        Assert.Equal(expected, Calendar.SprintAt(DateTimeOffset.Parse(closed, System.Globalization.CultureInfo.InvariantCulture)));

    [Fact]
    public void Day_between_sprints_names_the_one_that_finished_last()
    {
        var calendar = new SprintCalendar([Sprint("Sprint 3", "2025-08-25", "2025-09-05"), Sprint("Sprint 4", "2025-09-08", "2025-09-28")]);

        Assert.Equal("Sprint 3", calendar.SprintAt(new DateTimeOffset(2025, 9, 6, 15, 0, 0, TimeSpan.Zero)));
    }

    [Fact]
    public void Before_the_first_sprint_or_without_a_time_there_is_none()
    {
        Assert.Null(Calendar.SprintAt(new DateTimeOffset(2025, 9, 7, 0, 0, 0, TimeSpan.Zero)));
        Assert.Null(Calendar.SprintAt(null));
    }

    [Fact]
    public void Report_rows_carry_every_pull_request_field_and_the_sprint()
    {
        var pullRequest = new AzDoCompletedPullRequest(7, "Fix", "repo", "feature/x", "main", null, null, new DateTimeOffset(2025, 10, 7, 0, 0, 0, TimeSpan.Zero),
            "https://dev.azure.com/o/p/_git/repo/pullrequest/7", []);
        var query = new CompletedPullRequestsQuery("o", "p", DateTimeOffset.MinValue, DateTimeOffset.MaxValue);

        var report = CompletedPullRequestsReport.Create(query, new AzDoCompletedPullRequests([pullRequest], Truncated: false), Calendar, DateTimeOffset.UnixEpoch);
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(report, JsonSerializerOptions.Web));
        var row = json.RootElement.GetProperty("pullRequests")[0];

        Assert.Equal("Sprint 5", row.GetProperty("sprint").GetString());
        Assert.Equal(7, row.GetProperty("id").GetInt32());
        Assert.Equal("main", row.GetProperty("targetBranch").GetString());
    }

    private static AzDoSprint Sprint(string name, string start, string finish) =>
        new(name, $@"P\{name}", DateOnly.Parse(start, System.Globalization.CultureInfo.InvariantCulture), DateOnly.Parse(finish, System.Globalization.CultureInfo.InvariantCulture));
}
