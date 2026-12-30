using Saifa.Arcl;
using Saifa.Bridge;
using Saifa.Fleet;
using Saifa.Modbus;

namespace Saifa.Api;

/// <summary>
/// The running SAIFA: one ARCL session per robot, one to the fleet manager, and the device bridge.
/// Robots report status and device requests; the fleet manager reports jobs; SAIFA writes device
/// outputs, sends a docked spare to storage when a job is taken, and docks robots parked at storage.
/// </summary>
internal sealed class SaifaRuntime : ISaifaRuntime
{
    private readonly SaifaOptions options;
    private readonly TimeProvider time;
    private readonly Journal journal;
    private readonly DeviceBridge bridge;
    private readonly JobTracker tracker;
    private readonly Dictionary<string, RobotSession> robots;
    private readonly Lock jobsGate = new();
    private ArclConnection? fleet;
    private int jobNumber;

    public SaifaRuntime(SaifaOptions options, TimeProvider time, Journal journal)
    {
        this.options = options;
        this.time = time;
        this.journal = journal;
        tracker = new JobTracker(time);
        bridge = new DeviceBridge(options.Devices,
            (device, cancellation) => ModbusClient.ConnectAsync(device.Host, device.Port, cancellation),
            time, TimeSpan.FromSeconds(options.OutputTimeoutSeconds));
        robots = options.Robots.ToDictionary(r => r.Name, r => new RobotSession(r), StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyList<RobotView> Robots => options.Robots.Select(r => robots[r.Name].View()).ToList();

    public IReadOnlyList<OutputState> Outputs => bridge.Outputs;

    public IReadOnlyList<Job> Jobs
    {
        get { lock (jobsGate) return tracker.Jobs.ToList(); }
    }

    public IReadOnlyList<JournalEntry> Log(int count) => journal.Recent(count);

    public async Task<string> QueueTransportAsync(string pickup, string dropoff, CancellationToken cancellation)
    {
        var connection = fleet ?? throw new InvalidOperationException("The fleet manager is not connected.");
        var jobId = $"SAIFA_{Interlocked.Increment(ref jobNumber)}";
        await connection.SendAsync(ArclCommands.QueuePickupDropoff(pickup, dropoff, jobId), cancellation);
        journal.Write("fleet", $"Transport {jobId} requested from {pickup} to {dropoff}");
        return jobId;
    }

    public Task RunAsync(CancellationToken cancellation)
    {
        var sessions = robots.Values.Select(robot => KeepConnectedAsync(robot.Options.Name,
            () => ArclConnection.ConnectAsync(robot.Options.Host, robot.Options.Port, robot.Options.Password, cancellation),
            connection => RunRobotAsync(robot, connection, cancellation), cancellation)).ToList();
        if (options.FleetManager is { } manager)
            sessions.Add(KeepConnectedAsync("fleet manager",
                () => ArclConnection.ConnectAsync(manager.Host, manager.Port, manager.Password, cancellation),
                connection => RunFleetAsync(connection, cancellation), cancellation));
        return Task.WhenAll(sessions);
    }

    private async Task KeepConnectedAsync(string name, Func<Task<ArclConnection>> connect, Func<ArclConnection, Task> run,
        CancellationToken cancellation)
    {
        var reported = false;
        while (!cancellation.IsCancellationRequested)
        {
            try
            {
                await using var connection = await connect();
                journal.Write(name, "Connected");
                reported = false;
                await run(connection);
                journal.Write(name, "Connection closed");
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { return; }
            catch (Exception error)
            {
                if (!reported) journal.Write(name, $"Connection failed: {error.Message}");
                reported = true;
            }
            try { await Task.Delay(TimeSpan.FromSeconds(options.ReconnectSeconds), time, cancellation); }
            catch (OperationCanceledException) { return; }
        }
    }

    private async Task RunRobotAsync(RobotSession robot, ArclConnection connection, CancellationToken cancellation)
    {
        robot.Attach(connection);
        using var session = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        var polling = PollStatusAsync(connection, session.Token);
        try
        {
            while (await connection.ReadLineAsync(cancellation) is { } line)
            {
                if (DeviceCommand.TryParse(line, out var command))
                {
                    _ = HandleDeviceCommandAsync(robot.Options.Name, command, cancellation);
                    continue;
                }
                if (robot.Apply(line) is { } status && DockPolicy.ShouldDock(status, options.StorageGoal))
                    _ = DockLaterAsync(robot, cancellation);
            }
        }
        finally
        {
            robot.Detach();
            await session.CancelAsync();
            try { await polling; } catch (OperationCanceledException) { }
        }
    }

    private async Task PollStatusAsync(ArclConnection connection, CancellationToken cancellation)
    {
        var interval = TimeSpan.FromSeconds(options.StatusIntervalSeconds);
        while (!cancellation.IsCancellationRequested)
        {
            try { await connection.SendAsync(ArclCommands.Status, cancellation); }
            catch (IOException) { return; }
            await Task.Delay(interval, time, cancellation);
        }
    }

    private async Task HandleDeviceCommandAsync(string robot, DeviceCommand command, CancellationToken cancellation)
    {
        var result = await bridge.HandleAsync(robot, command, cancellation);
        var text = result.Route.Kind switch
        {
            RouteKind.Duplicate => $"{robot} repeated {command}; ignored",
            RouteKind.UnknownDevice => $"{robot} sent {command}; no device named {command.Device}",
            RouteKind.UnknownOutput => $"{robot} sent {command}; {command.Device} has no output {command.Output}",
            _ when result.Confirmed => $"{robot} sent {command}; {command.Device} output {command.Output} confirmed {(command.Open ? "ON" : "OFF")} after {result.Writes} write(s)",
            _ => $"{robot} sent {command}; {command.Device} output {command.Output} failed: {result.Error}",
        };
        journal.Write("bridge", text);
    }

    private async Task DockLaterAsync(RobotSession robot, CancellationToken cancellation)
    {
        if (!robot.TryStartDockTimer()) return;
        try
        {
            await Task.Delay(DockPolicy.Delay, time, cancellation);
            if (DockPolicy.ShouldDock(robot.Status, options.StorageGoal) && await robot.SendAsync(ArclCommands.Dock, cancellation))
                journal.Write(robot.Options.Name, "Parked at storage; sent to dock");
        }
        finally { robot.StopDockTimer(); }
    }

    private async Task RunFleetAsync(ArclConnection connection, CancellationToken cancellation)
    {
        fleet = connection;
        try
        {
            while (await connection.ReadLineAsync(cancellation) is { } line)
            {
                if (!QueueUpdate.TryParse(line, out var update)) continue;
                IReadOnlyList<JobEvent> events;
                lock (jobsGate) events = tracker.Apply(update);
                foreach (var change in events) OnJobEvent(change, cancellation);
            }
        }
        finally { fleet = null; }
    }

    private void OnJobEvent(JobEvent change, CancellationToken cancellation)
    {
        var job = change.Job;
        switch (change.Kind)
        {
            case JobEventKind.Queued:
                journal.Write("fleet", $"{job.JobId} queued");
                break;
            case JobEventKind.Assigned:
                journal.Write("fleet", $"{job.Robot} works on {job.JobId}");
                _ = SendSpareAsync(job.Robot!, cancellation);
                break;
            case JobEventKind.Completed:
                journal.Write("fleet", $"{job.JobId} completed");
                break;
            default:
                journal.Write("fleet", $"{job.JobId} {change.Kind.ToString().ToLowerInvariant()}");
                break;
        }
    }

    private async Task SendSpareAsync(string assigned, CancellationToken cancellation)
    {
        var spare = SparePolicy.ChooseSpare(assigned, Fleet());
        if (spare is null) return;
        journal.Write("fleet", $"{spare.Name} will go to {options.StorageGoal} in {options.SpareDelaySeconds:0.#} s");
        try { await Task.Delay(TimeSpan.FromSeconds(options.SpareDelaySeconds), time, cancellation); }
        catch (OperationCanceledException) { return; }

        var fleetNow = Fleet();
        var now = fleetNow.FirstOrDefault(r => r.Name == spare.Name);
        if (SparePolicy.ReplaceOffline(now, assigned, fleetNow) is { } replacement)
        {
            journal.Write("fleet", $"{spare.Name} went offline; {replacement.Name} goes to {options.StorageGoal} instead");
            now = spare = replacement;
        }
        if (!SparePolicy.StillAvailable(now))
        {
            journal.Write("fleet", $"{spare.Name} is no longer docked and online; not sent to {options.StorageGoal}");
            return;
        }
        if (await robots[spare.Name].SendAsync(ArclCommands.QueueDropoff(options.StorageGoal), cancellation))
            journal.Write("fleet", $"{spare.Name} sent to {options.StorageGoal}");
    }

    private IReadOnlyList<FleetRobot> Fleet() =>
        options.Robots.Select(r => robots[r.Name]).Select(r => new FleetRobot(r.Options.Name, r.Online, r.Status)).ToList();

    private sealed class RobotSession(RobotOptions options)
    {
        private readonly Lock gate = new();
        private ArclConnection? connection;
        private RobotStatus status = RobotStatus.Unknown;
        private int docking;

        public RobotOptions Options { get; } = options;
        public bool Online { get { lock (gate) return connection is not null; } }
        public RobotStatus Status { get { lock (gate) return status; } }

        public void Attach(ArclConnection value) { lock (gate) connection = value; }

        public void Detach() { lock (gate) connection = null; }

        /// <summary>Applies a line and returns the new status when the status line changed.</summary>
        public RobotStatus? Apply(string line)
        {
            lock (gate)
            {
                var next = status.Apply(line);
                var changed = next.Status != status.Status || next.ExtendedStatus != status.ExtendedStatus;
                status = next;
                return changed ? next : null;
            }
        }

        public async Task<bool> SendAsync(string command, CancellationToken cancellation)
        {
            var target = connection;
            if (target is null) return false;
            try { await target.SendAsync(command, cancellation); return true; }
            catch (IOException) { return false; }
            catch (ObjectDisposedException) { return false; }
        }

        public bool TryStartDockTimer() => Interlocked.CompareExchange(ref docking, 1, 0) == 0;

        public void StopDockTimer() => Interlocked.Exchange(ref docking, 0);

        public RobotView View()
        {
            lock (gate)
                return new RobotView(Options.Name, connection is not null, status.Status, status.ExtendedStatus, status.StateOfCharge,
                    status.Location.X, status.Location.Y, status.Location.Heading, status.LocalizationScore, status.Temperature);
        }
    }
}
