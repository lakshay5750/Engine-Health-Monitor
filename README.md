# Engine Health Monitor (C# + Python)

A Windows desktop app that reads engine sensor data, asks a Python machine-learning
service for the remaining useful life (RUL) of each engine, and shows health status,
trend charts and a fleet report.

```
C# WPF app  --(HTTP/JSON)-->  FastAPI  -->  Gradient-boosting model (joblib)
 charts, grid, status colours                trained on NASA C-MAPSS
```

## Folder layout
```
backend/          Python: features.py, train.py, main.py (FastAPI), make_sample_data.py
desktop-app/      C# .NET 8 WPF project (open EngineMonitor.csproj in Visual Studio 2022)
sample_data/      sample_engines.csv for trying the app
```

## 1. Backend (Python, VS Code)
```
cd backend
pip install -r requirements.txt
```
**Train on the real NASA data (recommended for your resume):**
1. Download the C-MAPSS dataset (NASA Prognostics Data Repository, or Kaggle "NASA C-MAPSS").
2. Copy `train_FD001.txt` into `backend/data/`.
3. `python train.py --data data/train_FD001.txt`

**Or quick test with synthetic data (no download):**
```
python make_sample_data.py
python train.py
```
Start the API (leave it running):
```
uvicorn main:app --reload
```
Check it at http://127.0.0.1:8000/docs

## 2. Desktop app (Visual Studio 2022, Windows)
1. Install Visual Studio 2022 Community with the ".NET desktop development" workload.
2. Open `desktop-app/EngineMonitor/EngineMonitor.csproj`. NuGet restores OxyPlot automatically.
3. Press F5.
4. Click **Load CSV...** and choose `sample_data/sample_engines.csv`
   (a raw C-MAPSS `.txt` file such as `test_FD001.txt` also works).
5. Click **Predict** for one engine, or **Predict all engines** for the fleet table.
6. **Export report...** saves the fleet summary as CSV.

## Features
- Load sensor CSV or raw C-MAPSS files, with clear errors for bad files
- Readings table, sensor trend chart, red anomaly markers (z-score > 2.5)
- RUL prediction per engine, with a Healthy / Warning / Critical status
- Fleet summary for all engines, colour coded; click a row to open that engine
- Adjustable API URL and warning/critical thresholds
- Friendly message if the backend is not running

## API
- `GET /health` - is the service up and the model loaded
- `POST /predict` - body: `engine_id`, `readings` (`cycle` + `sensors` dict), optional
  `warning_rul`, `critical_rul`. Returns predicted RUL, status and the RUL for every cycle.

## Model notes
- Features: 14 informative sensors, their 10-cycle rolling averages, and the cycle number.
- Target: RUL capped at 125 cycles (standard practice for C-MAPSS).
- Validation: engines are split into train and test, so no engine is in both.
- Report your own RMSE after training on the real data. Do not reuse numbers from the synthetic run.building
  
