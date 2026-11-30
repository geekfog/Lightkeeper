using Lightkeeper.Client.AzDo;

namespace Lightkeeper.Functions.Reports;

/// <summary>Names the sprint a moment falls in, from a team's scheduled sprints compared by UTC date.</summary>
public sealed class SprintCalendar(IEnumerable<AzDoSprint> sprints)
{
    private readonly AzDoSprint[] scheduled = [.. sprints.Where(s => s.Start is not null && s.Finish is not null)];

    /// <summary>
    /// The sprint whose dates include the day, the earliest-starting one when sprints overlap; between sprints, the one that finished last;
    /// null before the first sprint.
    /// </summary>
    public string? SprintAt(DateTimeOffset? moment)
    {
        if (moment is not { } value) return null;

        var day = DateOnly.FromDateTime(value.UtcDateTime);
        var started = scheduled.Where(s => s.Start <= day).ToList();
        var sprint = started.Where(s => day <= s.Finish).OrderBy(s => s.Start).FirstOrDefault() ?? started.OrderByDescending(s => s.Finish).FirstOrDefault();
        return sprint?.Name;
    }
}
