# Isolated argument handling

The live library diff is [one argument change](https://github.com/2Elemental-HQ/CliWrap/commit/991398c). The previous execution and event changes are withdrawn. The [first series](../README.md) remains historical evidence, including its failed stdout check. See [PR 1](https://github.com/2Elemental-HQ/CliWrap/pull/1) for final installed verification and review status.

## Evidence

[Protocol](protocol.md) · [Measured revision](https://github.com/2Elemental-HQ/CliWrap/commit/7e06c6186798f66d7a791e61c8b6f99d3ae16b5b) · [Hashes](sha256.txt) · [macOS argument samples](mac-micro.csv) · [Linux argument samples](linux-micro.csv) · [Document records](documents.csv) · [Checker controls](controls.csv) · [Linux duplex records](duplex.csv)

| Six tokens | Release | Base | Combined | Arguments only |
|---|---:|---:|---:|---:|
| B/op, both systems | 1,416 | 1,416 | 600 | 600 |
| macOS median ns/op | 269.68 | 267.91 | 130.58 | 132.50 |
| Linux median ns/op | 290.02 | 281.34 | 154.26 | 153.94 |

Ordinary escaping took 32 → 0 B/op in every block. The allocated array control recorded at least 280 B/op. These are preparation costs. Both installed test suites passed at the measured revision (macOS 130 passed, 14 skipped, Linux 132 passed, 12 skipped). Strict SDK package validation passed and the release-compiled 37,449-token corpus matched.

### Document diagnosis

The [old check](../Workloads.cs#L148-L156) joined EOF and byte mismatch in one exception. Its stack identifies stdout and rules out the separate trailing-data check. Warm index 5 expected 16,433 stdout bytes and 3 stderr bytes from 8,192 stdin bytes. Actual lengths, offset, stderr state and exit were never captured. A reader exception can close its pipe and initiate termination before the exit or sibling output is known. The order of reported failures alone cannot establish cause.

[The new probe](Focus.cs) checks raw arguments, counts completed writes, gives each invocation separate buffers and waits for both readers and the exit before comparing. Offset is zero-based, −1 on success. A read fault has a separate stream status. Controls distinguish EOF at 4,096, corruption at 4,096 and extra data at 8,193. All 224 calls matched both outputs, argv, input length and exit 0. Stdout completed first 10 times and stderr first 214 times. This is reader completion order. Both orders worked. The child shares the original seed and hex formatting contract. The diagnostic changes buffering and failure timing, so it cannot exclude a race or recover the old failure.

### Linux duplex

Each arm has 40 warm calls. The command is [built once](../Workloads.cs#L101-L125) before [timing](../Measure.cs#L26-L45). Both workloads use custom stdin and both output targets. Even the combined patch uses the full task join here. Its registrations and result adapter changed, while the empty-source shortcut and pull-event path are unreachable. Only the document builds arguments during each call. The isolated variant has the base execution and stream code.

| Arm | p50 ms | p95 ms | ops/s | Middle p95 ms |
|---|---:|---:|---:|---:|
| Release | 32.170 | 42.989 | 29.784 | 15.726 |
| Base | 31.247 | 39.947 | 30.739 | 14.585 |
| Combined | 30.514 | 40.280 | 30.767 | 16.265 |
| Arguments only | 32.340 | 46.740 | 29.253 | 13.521 |

The isolated arm exceeded the p95 guard against release (+8.73%) and base (+17.01%). Throughput was 1.78% and 4.83% lower respectively. Mean paired block time was slower in 4/8 and 5/8 blocks respectively. Mean middle time was 9.198 ms against 9.180 ms base. The remaining interval averaged 24.987 versus 23.352 ms. That interval includes launch, outer quarters and shutdown. The slowest isolated call used 38.324 ms of child CPU. The combined arm's previous 21.64% p95 increase against base was 0.84% here. Keep both series. These samples do not establish a causal streaming regression or a streaming improvement from preparing arguments.

## Reproduction

Use the [original environment](../method.md) and a fresh checkout with full history. The actual run reused the original verified references and byte-identical release child. Fresh source builds can differ in hash. Run serially. The collection scripts write CSV files in this directory. The final verification uses a separate package identity after the evidence commit. To reproduce both builds, use the measured revision for the first stage and the PR head for the last, preserving the ignored build directory.

```sh
sh docs/perf/arguments/prepare.sh
dotnet obj/perf/paired/arguments/Focus.dll controls
sh docs/perf/arguments/verify.sh arguments
sh docs/perf/arguments/collect.sh mac
sh docs/perf/arguments/collect.sh linux
(cd docs/perf/arguments && python3 report.py)
# On the final evidence revision
sh docs/perf/arguments/verify.sh final
```
