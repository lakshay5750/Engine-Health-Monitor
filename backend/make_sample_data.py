"""Creates SYNTHETIC C-MAPSS-style data so you can test the whole pipeline.
For your resume, train on the real NASA C-MAPSS files instead (see README)."""
import numpy as np
import pandas as pd
from features import COLS, SENSORS

rng = np.random.default_rng(42)
BASE = {f"s{i}": rng.uniform(50, 600) for i in range(1, 22)}
SIGN = {s: rng.choice([-1, 1]) for s in SENSORS}
MAG = {s: rng.uniform(0.02, 0.06) for s in SENSORS}


def make_engine(unit: int, life: int, upto: int | None = None) -> pd.DataFrame:
    wear = rng.uniform(0.0, 0.15)
    n = upto or life
    rows = []
    for c in range(1, n + 1):
        t = c / life
        row = {"unit": unit, "cycle": c, "setting1": rng.normal(0, 0.002),
               "setting2": rng.normal(0, 0.0003), "setting3": 100.0}
        for i in range(1, 22):
            s = f"s{i}"
            drift = SIGN[s] * MAG[s] * BASE[s] * (t ** 2 + wear) if s in SENSORS else 0.0
            row[s] = BASE[s] + drift + rng.normal(0, 0.004 * BASE[s])
        rows.append(row)
    return pd.DataFrame(rows, columns=COLS)


if __name__ == "__main__":
    train = pd.concat([make_engine(u, int(rng.integers(130, 360))) for u in range(1, 101)])
    train.to_csv("data/synthetic_train.txt", sep=" ", header=False, index=False, float_format="%.5f")

    # Small CSV (with header) for the desktop app: 4 engines at different stages of life.
    sample = pd.concat([make_engine(1, 250, 60), make_engine(2, 250, 170),
                        make_engine(3, 250, 220), make_engine(4, 250, 245)])
    sample.to_csv("../sample_data/sample_engines.csv", index=False, float_format="%.5f")
    print("Wrote data/synthetic_train.txt and ../sample_data/sample_engines.csv")
