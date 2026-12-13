"""Compare the unfiltered first 32 rows with distinct and tied use times."""
from pathlib import Path
import sqlite3
import time

db = sqlite3.connect(":memory:")
db.executescript(Path(".project-map/reviews/T-125/plan.sql").read_text().split(".timer")[0].replace(".bail on", ""))
for tied in (False, True):
    if tied:
        db.execute("UPDATE item SET used=1")
    for query in (
        "SELECT item.id, item.ttl IS NULL, item.path, item.used, item.app, item_text.text FROM item LEFT JOIN item_text ON item_text.rowid = item.id",
        "SELECT item.id, item.ttl IS NULL FROM item",
    ):
        query += " ORDER BY item.used DESC, item.id ASC"
        print("tied", tied, query)
        times = []
        for _ in range(5):
            start = time.monotonic()
            rows = db.execute(query).fetchmany(32)
            times.append(round((time.monotonic() - start) * 1000, 2))
            assert len(rows) == 32
            if tied:
                assert [row[0] for row in rows] == list(range(1, 33))
        print(times, "median ms", sorted(times)[2])
db.close()
