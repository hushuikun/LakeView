"""Rebuild the offline LakeView star subset from an original HYG 4.0 .csv.gz."""
import csv, gzip, math, struct, sys
from pathlib import Path

data = bytearray()
with gzip.open(sys.argv[1], 'rt', encoding='utf-8-sig', newline='') as raw:
    for row in csv.DictReader(raw):
        if row["id"] == "0" or not row["mag"] or float(row["mag"]) > 6.5:
            continue
        values = [float(row[k]) for k in ("rarad","decrad","mag")]
        values.append(float(row["ci"] or "0.43"))
        assert all(map(math.isfinite, values))
        data.extend(struct.pack("<4f", *values))
assert 8500 < len(data)//16 < 10000, "Incomplete HYG input"
(Path(__file__).resolve().parents[1] / "vendor/HYG.bin").write_bytes(data)
print(len(data)//16, "catalog stars, byte count", len(data))
