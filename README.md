# SAIFA — Service Application Interface For AGV

A .NET 10 rewrite of SAIFA (2018, .NET Framework WPF). SAIFA connects three systems on a shop floor:

- **AGV robots over ARCL.** SAIFA polls every robot for status once a second and listens for the text a robot
  sends when it reaches a goal, such as `storage_0_open`.
- **Modbus TCP devices**, such as doors. A robot request becomes a coil write, which SAIFA repeats until the
  readback confirms it or 50 s pass.
- **The fleet manager.** SAIFA follows the job queue. When a robot takes a job and another robot is online, it
  sends the first docked spare to the storage goal after a delay. A robot parked at storage is sent to its dock.

The behaviour follows the original models (`RobotModel`, `ArclPrikaz`, `DeviceOutputModel`, `FleetManagerModel`,
`SAIFAMainModel`). Two changes: a failed write can be retried by the robot (the original ignored the repeat),
and the spare is checked again for being docked when the delay ends. If the spare went offline by then, another
docked robot takes its place.

## Components

| Component | Project | Depends on |
|---|---|---|
| `component/arcl` | ARCL protocol: status lines, robot device requests, commands, connection with login | — |
| `component/modbus` | Modbus TCP: frames, read coils, write single coil, confirmed write | — |
| `component/fleet` | Queue updates, job tracking, spare and dock rules | arcl |
| `component/bridge` | Robot request → device output, duplicate suppression, per-device serialisation | arcl, modbus |
| `component/api` | Host that runs the sessions, and the HTTP API | bridge, fleet |

`components.json` maps each component to its project and tests. The layout stays inside the bounded .NET profile
of the IAE: plain `Microsoft.NET.Sdk` projects, lock files, xUnit and a pinned local feed in `packages/`.
That is why the API uses `HttpListener` instead of ASP.NET.

## API

| Request | Operation |
|---|---|
| `GET /api/robots` | `SaifaApi.GetRobots` |
| `GET /api/devices` | `SaifaApi.GetDevices` |
| `GET /api/jobs` | `SaifaApi.GetJobs` |
| `GET /api/log` | `SaifaApi.GetLog` |
| `POST /api/jobs` `{"pickup":"storage","dropoff":"line"}` | `SaifaApi.QueueTransport` |

The public methods of `SaifaApi` are the declared operations. `contract/` holds the reference contract and the
runtime configuration that the operator gives the IAE environment. A test fails when the surface changes.

## Run

```sh
dotnet run --project src/Saifa.Api -c Release -- config/saifa.json
```

`config/saifa.json` expects three robots, a fleet manager and two devices on loopback, as the simulator provides.

## Test

```sh
dotnet restore saifa.slnx --locked-mode
dotnet test saifa.slnx -c Release --no-restore
```

Tests use loopback sockets only and need no hardware.

## Delivery

The Incremental Assurance Engine (IAE) evaluates every pull request. It runs the checks that the change can influence
and reuses the evidence of the others. Merging to `main` approves the change: IAE evaluates `main` again, and when
every required check holds, it releases the component versions declared in `release/versions.json` and deploys them to
the demo. A change with a failing check is not released, even if it was merged.
