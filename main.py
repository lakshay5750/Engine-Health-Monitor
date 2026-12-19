"""FastAPI backend for the Engine Health Monitor desktop app.
Run:  uvicorn main:app --reload"""
from pathlib import Path

import joblib
import numpy as np
import pandas as pd
from fastapi import FastAPI, HTTPException
from pydantic import BaseModel, Field

from features import RUL_CAP, SENSORS, build_features

MODEL_PATH = Path(__file__).parent / "model.joblib"
model = joblib.load(MODEL_PATH) if MODEL_PATH.exists() else None

app = FastAPI(title="Engine Health Monitor API", version="1.0")


class Reading(BaseModel):
    cycle: int = Field(ge=1)
    sensors: dict[str, float]


class PredictRequest(BaseModel):
    engine_id: int = 1
    readings: list[Reading] = Field(min_length=1)
    warning_rul: float = 100
    critical_rul: float = 30


class SeriesPoint(BaseModel):
    cycle: int
    rul: float


class PredictResponse(BaseModel):
    engine_id: int
    cycles_observed: int
    predicted_rul: float
    status: str
    series: list[SeriesPoint]


def status_for(rul: float, warning: float, critical: float) -> str:
    if rul < critical:
        return "Critical"
    if rul < warning:
        return "Warning"
    return "Healthy"


@app.get("/health")
def health():
    return {"status": "ok", "model_loaded": model is not None}


@app.post("/predict", response_model=PredictResponse)
def predict(req: PredictRequest):
    if model is None:
        raise HTTPException(503, "Model not found. Run `python train.py` first.")
    if req.critical_rul >= req.warning_rul:
        raise HTTPException(422, "critical_rul must be smaller than warning_rul.")

    rows = []
    for r in req.readings:
        missing = [s for s in SENSORS if s not in r.sensors]
        if missing:
            raise HTTPException(422, f"Cycle {r.cycle} is missing sensors: {', '.join(missing)}")
        rows.append({"unit": req.engine_id, "cycle": r.cycle, **{s: r.sensors[s] for s in SENSORS}})

    df, X = build_features(pd.DataFrame(rows))
    preds = np.clip(model.predict(X), 0, RUL_CAP)
    series = [SeriesPoint(cycle=int(c), rul=round(float(p), 1)) for c, p in zip(df["cycle"], preds)]
    latest = series[-1].rul
    return PredictResponse(
        engine_id=req.engine_id,
        cycles_observed=len(series),
        predicted_rul=latest,
        status=status_for(latest, req.warning_rul, req.critical_rul),
        series=series,
    )
