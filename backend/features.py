"""Feature engineering shared by training (train.py) and serving (main.py)."""
import pandas as pd

# Raw C-MAPSS files have no header; this is the official column order.
COLS = ["unit", "cycle", "setting1", "setting2", "setting3"] + [f"s{i}" for i in range(1, 22)]

# Sensors that actually change as an engine degrades (the others are near-constant in FD001).
SENSORS = [f"s{i}" for i in (2, 3, 4, 7, 8, 9, 11, 12, 13, 14, 15, 17, 20, 21)]

WINDOW = 10      # rolling-average window, in cycles
RUL_CAP = 125    # common practice: early in life, RUL is treated as "healthy" (capped)


def build_features(df: pd.DataFrame):
    """Return (sorted dataframe, feature matrix X). Rows stay aligned."""
    df = df.sort_values(["unit", "cycle"]).reset_index(drop=True)
    rolling = (
        df.groupby("unit")[SENSORS]
        .rolling(WINDOW, min_periods=1)
        .mean()
        .reset_index(level=0, drop=True)
    )
    rolling.columns = [f"{c}_avg" for c in SENSORS]
    X = pd.concat([df[["cycle"] + SENSORS], rolling], axis=1)
    return df, X
