"""Summarize the fixed series, including failures. Run from this directory."""
import csv
import math
from statistics import mean, median

arms = ["release", "base", "combined", "arguments"]


def read(name):
    with open(name + ".csv") as f:
        return list(csv.DictReader(f))


docs = read("documents")
for arm in arms:
    cells = [x for x in docs if x["arm"] == arm]
    good = [x for x in cells if x["argv"] == "True" and x["sent"] == "8192"
            and x["write"] == x["out_diff"] == x["err_diff"] == "ok"
            and x["out_end"] == x["err_end"] == "eof"
            and x["status"] == "complete" and x["timeout"] == "False" and x["exit"] == "0"]
    print(arm, "documents passed / observed / planned", len(good), len(cells), 56,
          "stdout finished first", sum(x["out_order"] == "1" for x in cells))
    for x in cells:
        if x not in good:
            print(x)

for system in ("mac", "linux"):
    data = read(system + "-micro")
    for case in ("array", "escape", "argv"):
        for arm in arms:
            cells = [x for x in data if x["arm"] == arm and x["case"] == case]
            print(system, case, arm, len(cells), "median ns, range B",
                  round(median(float(x["ns_op"]) for x in cells), 3),
                  sorted({int(x["total_B"]) / int(x["n"]) for x in cells}))

rows = [x for x in read("duplex") if int(x["i"]) > 0]
summary = {}
blocks = {}
for arm in arms:
    cells = [x for x in rows if x["arm"] == arm]
    times = sorted(float(x["us"]) / 1000 for x in cells)
    middle = sorted(float(x["mid_us"]) / 1000 for x in cells)
    n = len(times)
    blocks[arm] = [mean(float(x["us"]) for x in cells if int(x["block"]) == b)
                   for b in range(1, 9)]
    p50, p95 = math.ceil(n * .5) - 1, math.ceil(n * .95) - 1
    summary[arm] = [times[p50], times[p95], 1000 / mean(times), middle[p50], middle[p95],
                    mean(int(x["B"]) for x in cells), max(int(x["peak"]) for x in cells),
                    mean(int(x["live1"]) for x in cells)]
    print(arm, n, "ms p50 p95, ops/s, mid ms p50 p95, B/op, peak, live",
          [round(v, 3) for v in summary[arm]])
for arm in ("combined", "arguments"):
    for ref in ("release", "base"):
        deltas = [100 * (a / b - 1) for a, b in zip(summary[arm], summary[ref])]
        paired = [100 * (a / b - 1) for a, b in zip(blocks[arm], blocks[ref])]
        print(arm, ref, "changes %", [round(v, 2) for v in deltas],
              "block time %", [round(v, 2) for v in paired],
              "median", round(median(paired), 2), "slower", sum(v > 0 for v in paired))
