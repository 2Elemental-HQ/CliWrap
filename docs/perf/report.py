"""Generate review tables from the sanitized CSV files. Python 3, no dependencies."""
import csv
import math
from pathlib import Path
from statistics import mean, median, stdev

root = Path(__file__).parent
arms = ["release", "base", "candidate", "direct"]
cases = ["short", "document", "duplex", "events", "soak"]
out = []


def read(name):
    with (root / (name + ".csv")).open() as f:
        return [{k: v if k in ("arm", "case") else float(v)
                 for k, v in row.items()} for row in csv.DictReader(f)]


def values(rows, key):
    return [r[key] for r in rows]


def rank(a, q):
    return sorted(a)[math.ceil(len(a) * q) - 1]


def table(columns):
    out.extend(["", "| " + " | ".join(columns) + " |",
                "|---" + "|---:" * (len(columns) - 1) + "|"])


def row(*args):
    out.append("| " + " | ".join(map(str, args)) + " |")


def ratio(a, b):
    return 100 * (a / b - 1)


def report(os):
    data = read(os)
    micro = read(os + "-micro")

    def get(case, arm, cold=False):
        return [r for r in data if r["case"] == case and r["arm"] == arm
                and (r["i"] == -1 if cold or case == "soak" else r["i"] > 0)]

    out.append(f"\n## {os}\n\n### Warm launches and whole endurance sessions")
    table(["Case", "Arm", "n", "p50 ms", "p95 ms", "SD ms", "ops/s", "mean B/op",
           "client CPU ms", "child CPU ms", "GC 0/1/2"])
    for case in cases:
        for arm in arms:
            rows = get(case, arm)
            t = values(rows, "us")
            row(case, arm, len(t), f"{rank(t,.5)/1000:.3f}", f"{rank(t,.95)/1000:.3f}",
                f"{stdev(t)/1000:.3f}", f"{1e6/mean(t):.3f}", f"{mean(values(rows,'B')):.0f}",
                f"{mean(values(rows,'cpu_us'))/1000:.3f}", f"{mean(values(rows,'child_us'))/1000:.3f}",
                "/".join(str(int(sum(values(rows,k)))) for k in ("g0", "g1", "g2")))

    out.append("\n### Candidate differences\n\nPositive time or byte changes are costs. "
               "Paired percentages compare mean wall time inside each block on shared successful indices. "
               "Other columns include every successful sample. A loss is a slower block.")
    table(["Case", "vs", "B/op", "p50 %", "p95 %", "ops/s %", "paired min / median / max %", "losses", "flags"])
    for case in cases:
        a = get(case, "candidate")
        for arm in ("release", "base", "direct"):
            b = get(case, arm)
            pairs = []
            for block in range(1, 9):
                x, y = [{r["i"]: r["us"] for r in rows if r["block"] == block} for rows in (a,b)]
                common = x.keys() & y.keys()
                if common:
                    pairs.append(ratio(mean(x[i] for i in common), mean(y[i] for i in common)))
            t, u = values(a, "us"), values(b, "us")
            p, q = (ratio(rank(t,f), rank(u,f)) for f in (.5,.95))
            rate = ratio(mean(u),mean(t))
            flags = [label for label, hit in (
                ("p50", p > 5), ("p95", q > 5), ("rate", rate < -5),
                ("heap", mean(values(a,"live1")) > 1.1 * mean(values(b,"live1"))),
                ("peak", max(values(a,"peak")) > 1.1 * max(values(b,"peak")))) if hit]
            row(case, arm, f"{mean(values(a,'B'))-mean(values(b,'B')):+.0f}", f"{p:+.2f}",
                f"{q:+.2f}", f"{rate:+.2f}", " / ".join(f"{f(pairs):+.2f}" for f in (min,median,max)),
                f"{sum(x>0 for x in pairs)}/{len(pairs)}", ", ".join(flags) or "—")

    out.append("\n### First call and memory\n\nCold columns use the first call per fresh host. "
               "Memory columns use warm samples or whole endurance sessions. RSS is a high-water mark. "
               "Live is mean managed bytes after collection. FD range is sampled after execution.")
    table(["Case", "Arm", "cold n", "cold p50 / p95 ms", "cold B/op", "max RSS MiB", "max child MiB",
           "live B", "FD range"])
    for case in cases:
        for arm in arms:
            cold = get(case, arm, True)
            t = values(cold,"us")
            rows = get(case,arm)
            fds = values(rows,"fd1")
            row(case, arm, len(t), f"{rank(t,.5)/1000:.2f} / {rank(t,.95)/1000:.2f}",
                f"{mean(values(cold,'B')):.0f}", f"{max(values(rows,'peak'))/2**20:.2f}",
                f"{max(values(rows,'child_peak'))/2**20:.2f}", f"{mean(values(rows,'live1')):.0f}",
                f"{min(fds):.0f}–{max(fds):.0f}")

    out.append("\n### Middle half of output\n\nRates are aggregate MiB/s across both outputs or lines/s. "
               "Unit is one 4 KiB equivalent or one line. The counter includes concurrent writes and runtime work.")
    table(["Case", "Arm", "n", "B/unit", "rate", "p50 ms", "p95 ms"])
    for case, units in (("duplex",2048), ("events",8192), ("soak",131072)):
        for arm in arms:
            rows = get(case,arm)
            t = values(rows,"mid_us")
            assert min(t) > 0
            row(case,arm,len(t),f"{mean(values(rows,'mid_B'))/units:.2f}",
                f"{units*1e6/mean(t)/(1 if case=='events' else 256):.1f}",
                f"{rank(t,.5)/1000:.3f}", f"{rank(t,.95)/1000:.3f}")

    out.append("\n### Preparation and controls\n\nMedian ns/op and median B/op across blocks. "
               "Range includes all candidate samples.")
    table(["Case", "release ns / B", "base ns / B", "candidate ns / B", "candidate B range"])
    for case in dict.fromkeys(r["case"] for r in micro):
        cells = []
        for arm in arms[:-1]:
            rows = [r for r in micro if r["case"] == case and r["arm"] == arm]
            assert len(rows) == 8
            bs = values(rows, "B_op")
            cells.append(f"{median(values(rows,'ns_op')):.2f} / {median(bs):.3f}")
        row(case, *cells, f"{min(bs):.3f}–{max(bs):.3f}")


out.append("# Measurements\n\nRead with the [method, failures and decision](README.md). "
           "Throughput uses successful execution time only. See the failure ledger before interpreting it.")
for system in ("mac", "linux"):
    if (root / (system + ".csv")).exists():
        report(system)
(root / "results.md").write_text("\n".join(out) + "\n")
