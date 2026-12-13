"""Compare independently transcribed readable titles and fixed-position samples."""
from pathlib import Path
from statistics import median
import sys

root = Path(__file__).parent

def measure(name, action):
    readings = {}
    samples = {}
    for line in (root / (name + ".log")).read_text().splitlines():
        if line.startswith("sample "):
            _, i, elapsed, score = line.split()
            samples[int(i)] = float(elapsed)
        if " display " in line:
            key, _, elapsed, *_ = line.split()
            if key.endswith("-" + action):
                assert key not in readings
                index = annotations[name, key]
                readings[key] = (samples[index], float(elapsed))
            samples = {}
    assert set(readings) == {f"{i}-{action}" for i in range(1, 4)}
    return tuple(median(series) for series in zip(*readings.values()))

annotations = {}
for row in (root / "titles.tsv").read_text().splitlines()[1:]:
    name, key, index, title = row.split("\t")
    expected = "T127 Basket sample 00000" if key.endswith("-open") else "T127 Zebra result 00003"
    assert title == expected and (name, key) not in annotations
    annotations[name, key] = int(index)

assert len(annotations) == 12
for action in ("open", "query"):
    before = measure("baseline", action)
    after = measure(sys.argv[1], action)
    print(action, "median readable, placed (ms)", before, "->", after)
    assert after[0] <= before[0], "readable title arrived later"
    if action == "open":
        assert after[1] <= before[1] * 0.70, "opening did not improve by 30%"
