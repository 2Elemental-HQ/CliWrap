# Reduce command execution overhead

One change set covers profiling, implementation and independent verification. This document describes the experiment and the conditions for accepting a patch. The fork starts at [prime a4788fc](https://github.com/2Elemental-HQ/CliWrap/commit/a4788fcee81176c718ecb2b03962393fcddf7480). Preserve the upstream copyright, MIT notice, authorship and existing tests.

**Review status.** [Measurements, failures and recommendations](perf/README.md) are available. The combined patch remains on hold pending a document validation failure, streaming regressions, Windows coverage and independent review.

## Compare the same work

1. Pin the [3.12.0 source](https://github.com/2Elemental-HQ/CliWrap/commit/d248489423b8a600d7bac83668c82a9637fc95ee) and verify the corresponding released package. Compare it with the unchanged fork base, the proposed patch and a direct System.Diagnostics.Process control. Record compiler, runtime, operating system, CPU, options, artifact hashes and exactly which files differ. Build in Release and exercise isolated installs. Never substitute a different build under the same cached identity.
2. Reuse the upstream test and dummy executable projects. Use the same executable, input bytes, argument tokens, environment, working directory, output checks, cancellation and process cleanup semantics across implementations. Keep consumer glue identical where possible and measure its allocations separately. Do not silently drop pipe draining, validation or cleanup to gain speed.
3. Profile before modifying code. Attribute managed allocations and CPU to command construction, argument handling, process launch, stream setup, copying, event delivery, cancellation and completion. Distinguish wrapper work from adapter work, runtime overhead and child execution. Establish the budget and paired comparisons before tuning. Attach the baseline even when an optimization fails.

## Make the smallest effective patch

- Preserve public API and binary compatibility, target frameworks, existing defaults and observable behavior. Keep the diff easy to compare with upstream. Only change sites supported by profiles. Do not add a competing execution engine, provider integrations or unrelated dependencies.
- For one-shot commands, test repeated configurations and varying arguments, raw binary input and independent stdout and stderr. For interactive sessions, exercise incremental input, partial reads, bounded backpressure, simultaneous streams, slow readers and cancellation under load.
- Aim for zero additional managed bytes per warmed chunk or event on paths that can reuse buffers. Prove the measurement with a consumed result and an allocating control. Separate start, first use, steady state, result ownership and exceptional paths. Show unavoidable allocations explicitly. No blanket zero-allocation claim for launching an OS process.
- Avoid shared mutable command state. Prove concurrent reuse, buffer lifetime and return on every completion path. Never expose bytes, arguments or environment from a previous operation. Retain all supported cancellation, shutdown and process-tree guarantees.

## Evidence required before acceptance

- [ ] Run targeted upstream regressions locally. Compare real end-to-end outcomes of released, base and candidate packages. Verify exact bytes and arguments including whitespace, quotes, Unicode and empty values. Test early exit before input drains, nonzero exits, pipe faults, cancellation, timeout, inherited handles, descendants, concurrent invocations, repeated cleanup and resource leaks. Verify both expected output and side effects.
- [ ] Measure matched runs on Linux in an isolated container and on macOS. Cover supported Windows behavior for affected platform code. Include real one-shot document generation and long-lived streaming consumer checks using redistributable fixtures or sanitized external validation. Check the resulting content and error semantics. No credentials, private data, private artifacts or vendor binaries in this repository.
- [ ] Compare cold and warm runs with balanced interleaved order, identical preceding workloads and an exclusive test window. Include throughput, p50/p95, CPU, B/op, B/chunk, GC, peak and retained memory, process and handle counts. Measure the client, worker and children separately where possible. Use process-level or allocation-trace evidence for async work spanning threads. Retain raw samples, failures and variance. Record commands that reproduce the report.
- [ ] Demonstrate material allocation savings against the published library without unexplained latency, throughput, memory or compatibility regressions. Report remaining gaps against direct Process for each workload. A faster local path cannot offset a slower worker without an explicit decision. Give a retain or adopt recommendation for each workload and identify upstreamable changes.
- [ ] Review independently against the exact commit and installed package hashes. Keep all evidence in this PR. No package publication, changes to downstream consumers or upstream submission as part of this work.
