# Clon

Clon is a cross-platform, single-node job scheduler daemon and CLI built with C# and .NET 10. It runs scheduled shell commands from a JSON configuration file with hot-reload, overlap protection, process-tree supervision, and per-run log capture.

## Quick Start

### Prerequisites
- .NET 10 SDK

### Build & Publish
Publishing as a standalone binary is recommended so OS process-name checks (`clon`) work reliably when verifying the daemon PID:

```bash
dotnet publish src/Clon.Cli -c Release -r <rid> --self-contained false
```

*(Replace `<rid>` with your runtime identifier, e.g., `win-x64`, `linux-x64`, or `osx-arm64`.)*

### Commands

| Command | Description |
| :--- | :--- |
| `clon start` | Launches the background daemon if it is not already running. |
| `clon status` | Reports whether the daemon is running along with its PID. |
| `clon stop` | Signals a graceful shutdown and waits before falling back to a forced kill. |

*(The `daemon` subcommand is internal and invoked automatically by `clon start`.)*

## Configuration (`clontab.json`)

Clon reads its schedule from `~/.clon/clontab.json` (`%USERPROFILE%\.clon\clontab.json` on Windows). Create or edit this file directly to define jobs:

```json
[
  {
    "Id": "heartbeat",
    "CronExpression": "*/5 * * * *",
    "Command": "echo Clon is alive"
  },
  {
    "Id": "daily-cleanup",
    "CronExpression": "0 2 * * *",
    "Command": "dotnet --info",
    "WorkingDirectory": "/path/to/existing/directory"
  }
]
```

### Schema

| Field | Required | Notes |
| :--- | :--- | :--- |
| `Id` | Yes | Unique, filename-safe identifier (used for log directories). |
| `CronExpression` | Yes | Standard 5-field cron expression evaluated in UTC. |
| `Command` | Yes | Shell command executed via `cmd.exe /c` (Windows) or `/bin/sh -c` (Unix). |
| `WorkingDirectory` | No | Defaults to the current directory; if set, the directory must exist on disk. |

Keys are case-sensitive (PascalCase). Saving `clontab.json` hot-reloads the schedule automatically without restarting the daemon. If an edit contains invalid JSON, duplicate IDs, bad cron syntax, or a missing directory, the error is logged to `clon.log` and the existing active schedule remains untouched.

## Architecture & Key Design Decisions

Clon is split into two projects:
- **`Clon.Cli`**: Thin `System.CommandLine` entry point handling `start`, `status`, `stop`, and PID validation.
- **`Clon.Daemon`**: Background host running three coordinated workers—`FileWatcher` (config reloads), `JobScheduler` (execution loop), and `StopWatcher` (shutdown signaling).

Key engineering highlights:
- **Min-heap scheduling & overlap protection**: Aligns to UTC minute boundaries via `PeriodicTimer` and pops only due jobs from a `PriorityQueue` min-heap, avoiding full-schedule scans on every tick. In-flight jobs are tracked in a `ConcurrentDictionary` so a slow job cannot overlap with its next scheduled tick, and missed ticks are coalesced cleanly.
- **Debounced, fault-tolerant hot-reload**: `FileSystemWatcher` events are debounced (150ms) and serialized with `SemaphoreSlim`. Configuration is parsed using source-generated `System.Text.Json` before atomically swapping the active schedule.
- **Layered graceful shutdown & PID-reuse guard**: `clon stop` drops a stop signal file; the daemon drains in-flight jobs for up to 20 seconds before terminating remaining process trees, backed by a 25-second CLI hard-kill failsafe. PID lookups verify the target process name to guard against OS PID reuse.
- **Concurrent log capture & pruning**: Captures child `stdout` and `stderr` concurrently into timestamped per-job logs (`yyyyMMddTHHmmssZ.log`), automatically pruned to the latest 20 runs.

## Runtime Files & Log Layout

All runtime state and logs live under `~/.clon/`:

```text
~/.clon/
├── clontab.json                     # Persistent: user-owned schedule config
├── clon.log                         # Persistent: daemon lifecycle, reloads, and errors
├── logs/
│   └── <jobId>/
│       └── 20261227T120000Z.log     # Persistent: per-run stdout/stderr (latest 20 kept)
├── clon.pid                         # Ephemeral: active daemon PID (removed on exit)
└── clon.stop                        # Ephemeral: graceful shutdown signal (consumed on stop)
```

## Scope & Trade-offs

- **Single-node by design**: Clon is intentionally built as a lightweight local daemon with no external database or message broker. Evolving it to a multi-node scheduler would require moving schedule state and lease locks to an external store (e.g., Postgres/Redis) with distributed worker queues.
- **Standalone binary assumption**: PID validation matches the daemon's process name against the current CLI executable name, which assumes a published standalone binary rather than `dotnet run`.

## License

MIT — see [LICENSE](LICENSE) for details.