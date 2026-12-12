namespace Saifa.Fleet;

public enum JobState { Queued, Assigned, Completed, Failed, Cancelled }

public sealed record Job(string JobId, string? Pickup, string? Dropoff, string? Robot, JobState State, DateTimeOffset QueuedAt, DateTimeOffset UpdatedAt);

/// <summary>What changed for a job after one queue update. The original SAIFA reacted to exactly these three events.</summary>
public enum JobEventKind { Queued, Assigned, Completed, Failed, Cancelled }

public sealed record JobEvent(JobEventKind Kind, Job Job);

/// <summary>Builds the job list from fleet manager queue updates and reports job events.</summary>
public sealed class JobTracker(TimeProvider time)
{
    private readonly Dictionary<string, Job> jobs = new(StringComparer.Ordinal);

    public IReadOnlyCollection<Job> Jobs => jobs.Values;

    public IReadOnlyList<JobEvent> Apply(QueueUpdate update)
    {
        var events = new List<JobEvent>();
        var now = time.GetUtcNow();
        var isNew = !jobs.TryGetValue(update.JobId, out var job);
        job ??= new Job(update.JobId, null, null, null, JobState.Queued, now, now);
        if (job.State is JobState.Completed or JobState.Failed or JobState.Cancelled) return events;

        job = job with
        {
            Pickup = update.IsPickup ? update.Goal : job.Pickup,
            Dropoff = update.IsDropoff ? update.Goal : job.Dropoff,
            UpdatedAt = now,
        };
        if (isNew) events.Add(new JobEvent(JobEventKind.Queued, job));

        if (update.Robot is { } robot && job.Robot is null)
        {
            job = job with { Robot = robot, State = JobState.Assigned };
            events.Add(new JobEvent(JobEventKind.Assigned, job));
        }

        var finished = update.Status switch
        {
            "Completed" when update.IsDropoff => JobState.Completed,
            "Failed" => JobState.Failed,
            "Cancelled" => JobState.Cancelled,
            _ => (JobState?)null,
        };
        if (finished is { } state)
        {
            job = job with { State = state };
            events.Add(new JobEvent(state switch
            {
                JobState.Completed => JobEventKind.Completed,
                JobState.Failed => JobEventKind.Failed,
                _ => JobEventKind.Cancelled,
            }, job));
        }

        jobs[update.JobId] = job;
        return events;
    }
}
