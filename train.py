"""Train the remaining-useful-life (RUL) model.
Usage:  python train.py --data data/train_FD001.txt     (real NASA data)
        python train.py                                  (synthetic test data)"""
import argparse
import joblib
import numpy as np
import pandas as pd
from sklearn.ensemble import HistGradientBoostingRegressor
from sklearn.metrics import mean_absolute_error, mean_squared_error
from sklearn.model_selection import GroupShuffleSplit

from features import COLS, RUL_CAP, build_features

parser = argparse.ArgumentParser()
parser.add_argument("--data", default="data/synthetic_train.txt")
parser.add_argument("--out", default="model.joblib")
args = parser.parse_args()

# Real files have 26 columns separated by spaces (and trailing spaces).
df = pd.read_csv(args.data, sep=r"\s+", header=None, usecols=range(len(COLS)), names=COLS)
df, X = build_features(df)
df["rul"] = (df.groupby("unit")["cycle"].transform("max") - df["cycle"]).clip(upper=RUL_CAP)
y = df["rul"]

# Split by engine so no engine appears in both train and test.
train_idx, test_idx = next(GroupShuffleSplit(test_size=0.2, random_state=0).split(X, y, groups=df["unit"]))
model = HistGradientBoostingRegressor(max_iter=300, learning_rate=0.08, random_state=0)
model.fit(X.iloc[train_idx], y.iloc[train_idx])

pred = np.clip(model.predict(X.iloc[test_idx]), 0, RUL_CAP)
rmse = mean_squared_error(y.iloc[test_idx], pred) ** 0.5
mae = mean_absolute_error(y.iloc[test_idx], pred)
print(f"Held-out engines -> RMSE: {rmse:.2f} cycles, MAE: {mae:.2f} cycles")

# Refit on everything for the final model.
model.fit(X, y)
joblib.dump(model, args.out)
print(f"Saved {args.out}")
