using Xunit;
using Saifa.Fleet;

namespace Saifa.Fleet.Tests;

public sealed class JobTrackerTests
{
    private readonly JobTracker tracker = new(TimeProvider.System);

    [Fact]
    public void Transport_goes_through_queued_assigned_and_completed()
    {
        var events = new List<JobEventKind>();
        foreach (var line in new[]
        {
            Line("PICKUP1", "Pending", "storage", "None"),
            Line("DROPOFF2", "Pending", "line", "None"),
            Line("PICKUP1", "InProgress", "storage", "R1"),
            Line("PICKUP1", "Completed", "storage", "R1"),
            Line("DROPOFF2", "InProgress", "line", "R1"),
            Line("DROPOFF2", "Completed", "line", "R1"),
        })
            events.AddRange(tracker.Apply(Parse(line)).Select(e => e.Kind));

        Assert.Equal([JobEventKind.Queued, JobEventKind.Assigned, JobEventKind.Completed], events);
        var job = Assert.Single(tracker.Jobs);
        Assert.Equal(("storage", "line", "R1", JobState.Completed), (job.Pickup, job.Dropoff, job.Robot, job.State));
    }

    [Fact]
    public void Completed_pickup_does_not_complete_the_job()
    {
        tracker.Apply(Parse(Line("PICKUP1", "InProgress", "storage", "R1")));
        Assert.Empty(tracker.Apply(Parse(Line("PICKUP1", "Completed", "storage", "R1"))));
        Assert.Equal(JobState.Assigned, Assert.Single(tracker.Jobs).State);
    }

    [Theory]
    [InlineData("Failed", JobEventKind.Failed)]
    [InlineData("Cancelled", JobEventKind.Cancelled)]
    public void Failed_or_cancelled_segment_ends_the_job(string status, JobEventKind kind)
    {
        tracker.Apply(Parse(Line("PICKUP1", "Pending", "storage", "None")));
        Assert.Equal(kind, Assert.Single(tracker.Apply(Parse(Line("PICKUP1", status, "storage", "None")))).Kind);
    }

    [Fact]
    public void Finished_job_ignores_later_updates()
    {
        tracker.Apply(Parse(Line("DROPOFF2", "Completed", "line", "R1")));
        Assert.Empty(tracker.Apply(Parse(Line("DROPOFF2", "InProgress", "line", "R2"))));
        Assert.Equal("R1", Assert.Single(tracker.Jobs).Robot);
    }

    private static string Line(string segment, string status, string goal, string robot) =>
        $"QueueUpdate: {segment} SAIFA_1 10 {status} None Goal \"{goal}\" \"{robot}\" 01/08/2019 10:23:16 0";

    private static QueueUpdate Parse(string line)
    {
        Assert.True(QueueUpdate.TryParse(line, out var update));
        return update;
    }
}
