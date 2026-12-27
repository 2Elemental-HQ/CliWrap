# Reproducing the execution measurements

Use a fresh checkout of this PR with its Git history. Generated projects, logs, installs and raw console output stay under the ignored `obj/perf` directory. Collection and checks write the corresponding CSVs in this directory of the checkout. Preserve the committed data for comparison. No package is published. The [decision rules](protocol.md) were set before profiling. The endurance extension was set before the confirmation series.

## Provenance

| Arm | Source | Installed package |
|---|---|---|
| release | `d248489423b8a600d7bac83668c82a9637fc95ee` from the signed package metadata | CliWrap 3.12.0, repository signature verified |
| source | same commit, unmodified archive | 3.12.0-source |
| base | `a4788fcee81176c718ecb2b03962393fcddf7480` | 3.12.0-base |
| candidate | `ac085938a5287ae19fb1dbd53a95a7f1d67f7fed` | 3.12.0-perf.ac085938a528 |
| direct | same release client executing its Process branch | no wrapper calls in the direct execution path |

The two baseline trees differ only in ArgumentEscapingSpecs.cs, ExecutionSpecs.cs, Directory.Packages.props (CliFx 3.0.1 → 3.1.0) and Readme.md. Library sources match. Source is a separate provenance check with the same tests and three launches per regular workload per OS, outside the four-arm comparison. The candidate changes library files ArgumentsBuilder.cs, Command.cs, Command.Execution.cs and PullEventStreamCommandExtensions.cs. It adds ExecutionOverheadSpecs.cs and InheritCommand.cs for tests. The other PR changes are documentation and measurement files.

Build host and macOS measurements used macOS 27.0.1 arm64, Apple M4 Max, 16 logical CPUs, SDK 11.0.101, compiler 5.12.0-1.26569.104 and runtime 11.0.1. Linux used an isolated arm64 container on that host, Ubuntu 26.04.1, kernel 7.2.12 and runtime 11.0.0. The SDK 11.0.100 image digest was `sha256:2794448a07118a6eaf00f29ab5d2bf44928517ce5ff86505a63a69230374f599`. No network, 2 GiB limit, 512 PID limit, init for reaping and a read-only input mount copied to private storage. Tests used a four-CPU quota. Timings exposed all 16 logical CPUs. Serial measurement windows followed load and conflict checks. No simultaneous benchmark or test job was scheduled. Background OS activity and VM scheduling are uncontrolled.

All clients use Release net11.0. Builds use separate versions, local package sources and fresh client caches. [SHA-256](sha256.txt) records the exact packages, installed assemblies and managed probes used here. Installed DLLs were compared with the restored assets, test directories and container copies. Rebuilding can change hashes through build location, commit metadata or archive timestamps. Record new identities rather than substituting under a previously populated cache key.

## Commands

Requires a macOS arm64 host with .NET 11, the Linux arm64 SDK image, Docker, Python 3 and the repository's build dependencies. Keep the checkout path short enough for the test platform's 103-byte socket limit. Use a reserved idle window and run one command at a time from the repository root.

```sh
umask 077
sh docs/perf/prepare.sh
sh docs/perf/test.sh
sh docs/perf/collect.sh mac
sh docs/perf/collect.sh linux
sh docs/perf/checks/check.sh
sh docs/perf/checks/corpus.sh
python3 docs/perf/report.py
```

Check each private test log and the two `failed-*` files before reading the tables. Preserve failures and incomplete blocks. Do not mix new rows with existing runs. [Test totals](tests.csv) were transcribed from the eight installed-suite summaries. The same test assembly and managed dummy were used in each arm with the installed library substituted before launch. The Linux apphost was cross-published from the same dummy project. The separate [corpus check](checks/corpus.sh) substitutes assemblies into a client built against the release.

## Workloads and attribution

* [Runner](run.sh) rotates the order across four blocks and reverses the order in the next four. One fresh host per workload, arm and block. Each operation starts a real child. The environment is cleared except for disabled tiered compilation. All variants run the same synthetic [child](Workloads.cs) with the same runtime and working directory. Every timed call includes launch, pipe work, exit and disposal. A 20-second cancellation source is created before timing. PID cleanup is checked afterwards. The direct control closes the same short-command pipes, checks exit, drains both redirected outputs otherwise, and registers a tree kill for cancellation. It does not implement CliWrap's shutdown hooks, graceful signaling, exception model or event contract.
* Short reuses a command with empty pipes and a no-output child. Document formats new arguments on each call, including an empty value, Unicode, quotes and a trailing backslash. It sends 8,192 seeded bytes, checks the complete HTML title and hex payload and checks three stderr bytes. The direct control uses prepared raw arguments. Input generation and expected bytes are outside timing. Direct document is a lower-level reference, not a fully general escaping implementation.
* Duplex sends 2,048 writes of 4 KiB to one process. It echoes 8 MiB to each stream. Both arms share the same bounded buffers, incremental writes and concurrent readers, including partial reads. Soak repeats the payload 64 times without restarting, for 512 MiB input and 1 GiB output. Events checks 8,192 lines on each stream, 16 ASCII characters plus LF per line. The typed path also checks the terminal event. Direct readers skip the ordered channel and event objects.
* [Measurement](Measure.cs) uses monotonic elapsed time and precise process-wide managed allocation deltas across all client threads. The values include runtime and consumer work. Same-child controls help estimate that cost, but subtracting them cannot precisely isolate each call site. CPU is user plus system from getrusage for self and reaped children separately. CPU can exceed wall time. Peak RSS is cumulative in the host or its reaped children. Linux child high-water marks can include the pre-exec parent footprint. These counters do not isolate child managed allocations. Forced collections and descriptor sampling sit outside the timed interval. Forced collections reduce comparability with continuously active production hosts.
* [Microbenchmarks](Probe.cs) warm and consume each result. Construction, escaping, one linked cancellation source, completed-task joins, pipe setup, an owned result, an event and memory copies are isolated probes. These are not additive or an allocation trace. The 1 MiB target includes a full-byte comparison. A 4 KiB prebuilt source and direct copy share an existing sink. The scheduled array is the cross-thread positive control. [Synchronous checks](checks/Check.cs) additionally verify synchronous completion before interpreting thread bytes. The early [pilot](pilot.csv) used 50,000 working-directory and wrap operations in a different directory and a smaller set of probes. [Preflight](preflight.csv) used one warm sample, a fresh working-directory lookup in the direct control and an earlier EOF loop. Neither contributes to confirmation statistics.

## Data dictionary

In the launch CSVs, `i=-1` is the first execution after setup in a fresh host, `0` is warm-up and `1..5` are warm calls. Soak has a single whole session per block. Cold excludes starting the measurement host itself. `us` is wall time in microseconds, `B` is allocated client bytes, `cpu_us` and `child_us` are CPU deltas. Peak RSS and live managed heap are bytes. `live0/1` are before/after forced collections at the two boundaries. `fd0/1` are open descriptor counts, including the directory probe. `g0/1/2` count collections inside timing. `mid_us` and `mid_B` span 25% through 75% of combined output, zero when unused. Concurrent reads can overshoot a boundary by a partial block. Micro files report per-operation wall ns, allocated bytes and CPU ns.

[Report generator](report.py) uses nearest-rank latency quantiles, sample standard deviation, successful count divided by summed wall time, arithmetic means for per-call allocations and CPU, and paired block means on matching successful indices. Eight cold samples make p95 the maximum. These comparisons describe one machine. Timing differences are not significance tests. The [failure ledger](README.md#failure-ledger) is part of the results.
