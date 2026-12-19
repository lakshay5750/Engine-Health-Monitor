using System.Collections.ObjectModel;
using System.Data;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using OxyPlot;
using OxyPlot.Annotations;
using OxyPlot.Axes;
using OxyPlot.Series;

namespace EngineMonitor;

public partial class MainWindow : Window
{
    private readonly ApiClient _api = new();
    private Dictionary<int, List<Reading>> _engines = new();
    private readonly ObservableCollection<FleetRow> _fleet = new();
    private bool _busy;

    public MainWindow()
    {
        InitializeComponent();
        FleetGrid.ItemsSource = _fleet;
        SetMessage("Click 'Load CSV...' and choose sample_data/sample_engines.csv to start.");
    }

    // ---------- Loading ----------

    private void LoadButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "Sensor data (*.csv;*.txt)|*.csv;*.txt|All files (*.*)|*.*",
            Title = "Choose an engine sensor file"
        };
        if (dialog.ShowDialog() != true) return;

        try
        {
            var data = DataLoader.Load(dialog.FileName);
            EngineBox.ItemsSource = null;   // clear the old selection before swapping data
            _engines = data.Engines;
            _fleet.Clear();
            ResetStatusCard();
            RulPlot.Model = null;

            SensorBox.ItemsSource = data.Sensors;
            SensorBox.SelectedItem = data.Sensors.Contains("s11") ? "s11" : data.Sensors[0];
            EngineBox.ItemsSource = _engines.Keys.OrderBy(k => k).ToList();
            EngineBox.SelectedIndex = 0;

            SetMessage($"Loaded {_engines.Count} engine(s), " +
                       $"{_engines.Values.Sum(l => l.Count)} readings from {Path.GetFileName(dialog.FileName)}.");
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Could not load file", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    // ---------- Selection changes ----------

    private void EngineBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (EngineBox.SelectedItem is not int id) return;
        ShowReadingsTable(id);
        DrawSensorPlot();
        ResetStatusCard();
        RulPlot.Model = null;
    }

    private void SensorBox_SelectionChanged(object sender, SelectionChangedEventArgs e) => DrawSensorPlot();

    private void FleetGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (FleetGrid.SelectedItem is FleetRow row) EngineBox.SelectedItem = row.EngineId;
    }

    // ---------- Predict ----------

    private async void PredictButton_Click(object sender, RoutedEventArgs e)
    {
        if (EngineBox.SelectedItem is not int id)
        {
            SetMessage("Load a file and pick an engine first.");
            return;
        }
        if (!TryReadSettings(out double warn, out double crit)) return;

        await RunBusyAsync(async () =>
        {
            var result = await _api.PredictAsync(id, _engines[id], warn, crit);
            ShowResult(result, warn, crit);
            SetMessage($"Engine {id}: predicted RUL {result.PredictedRul:F1} cycles ({result.Status}).");
        });
    }

    private async void PredictAllButton_Click(object sender, RoutedEventArgs e)
    {
        if (_engines.Count == 0)
        {
            SetMessage("Load a file first.");
            return;
        }
        if (!TryReadSettings(out double warn, out double crit)) return;

        await RunBusyAsync(async () =>
        {
            _fleet.Clear();
            foreach (int id in _engines.Keys.OrderBy(k => k))
            {
                SetMessage($"Predicting engine {id}...");
                var r = await _api.PredictAsync(id, _engines[id], warn, crit);
                _fleet.Add(new FleetRow
                {
                    EngineId = id, Cycles = r.CyclesObserved, Rul = r.PredictedRul, Status = r.Status
                });
            }
            int critical = _fleet.Count(f => f.Status == "Critical");
            SetMessage($"Done. {_fleet.Count} engines checked, {critical} critical.");
        });
    }

    private async Task RunBusyAsync(Func<Task> work)
    {
        if (_busy) return;
        _busy = true;
        PredictButton.IsEnabled = PredictAllButton.IsEnabled = false;
        try
        {
            _api.BaseUrl = UrlBox.Text.Trim();
            await work();
        }
        catch (HttpRequestException)
        {
            SetMessage($"Cannot reach the backend at {_api.BaseUrl}. Start it with: uvicorn main:app --reload");
            MessageBox.Show($"Cannot reach the backend at {_api.BaseUrl}.\n\nStart it first (in the backend folder):\nuvicorn main:app --reload",
                "Backend not running", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        catch (TaskCanceledException)
        {
            SetMessage("The backend took too long to respond (timeout).");
        }
        catch (ApiException ex)
        {
            SetMessage(ex.Message);
            MessageBox.Show(ex.Message, "API error", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            _busy = false;
            PredictButton.IsEnabled = PredictAllButton.IsEnabled = true;
        }
    }

    private bool TryReadSettings(out double warn, out double crit)
    {
        bool ok = double.TryParse(WarnBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out warn)
                  & double.TryParse(CritBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out crit);
        if (!ok || crit >= warn)
        {
            SetMessage("Thresholds must be numbers, and 'Critical below' must be smaller than 'Warning below'.");
            return false;
        }
        return true;
    }

    // ---------- Export ----------

    private void ExportButton_Click(object sender, RoutedEventArgs e)
    {
        if (_fleet.Count == 0)
        {
            SetMessage("Click 'Predict all engines' first, then export.");
            return;
        }
        var dialog = new SaveFileDialog { Filter = "CSV file (*.csv)|*.csv", FileName = "engine_health_report.csv" };
        if (dialog.ShowDialog() != true) return;

        var sb = new StringBuilder("engine_id,cycles_observed,predicted_rul,status\n");
        foreach (var f in _fleet)
            sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"{f.EngineId},{f.Cycles},{f.Rul:F1},{f.Status}"));
        File.WriteAllText(dialog.FileName, sb.ToString());
        SetMessage($"Report saved to {dialog.FileName}");
    }

    // ---------- Display helpers ----------

    private void ShowReadingsTable(int id)
    {
        var data = _engines[id];
        var sensors = data[0].Sensors.Keys.ToList();
        var table = new DataTable();
        table.Columns.Add("cycle", typeof(int));
        foreach (var s in sensors) table.Columns.Add(s, typeof(double));
        foreach (var r in data)
        {
            var row = table.NewRow();
            row["cycle"] = r.Cycle;
            foreach (var s in sensors) row[s] = Math.Round(r.Sensors[s], 3);
            table.Rows.Add(row);
        }
        ReadingsGrid.ItemsSource = table.DefaultView;
    }

    private void DrawSensorPlot()
    {
        if (EngineBox.SelectedItem is not int id || SensorBox.SelectedItem is not string sensor) return;
        var data = _engines[id];
        var values = data.Select(r => r.Sensors.GetValueOrDefault(sensor)).ToArray();

        var model = new PlotModel { Title = $"Engine {id} - sensor {sensor} over time" };
        model.Axes.Add(new LinearAxis { Position = AxisPosition.Bottom, Title = "Cycle" });
        model.Axes.Add(new LinearAxis { Position = AxisPosition.Left, Title = sensor });

        var line = new LineSeries { Color = OxyColors.SteelBlue, Title = sensor };
        for (int i = 0; i < data.Count; i++) line.Points.Add(new DataPoint(data[i].Cycle, values[i]));
        model.Series.Add(line);

        // Simple anomaly highlighting: mark points more than 2.5 standard deviations from the mean.
        double mean = values.Average();
        double sd = Math.Sqrt(values.Select(v => (v - mean) * (v - mean)).Average());
        if (sd > 1e-9)
        {
            var anomalies = new ScatterSeries
            {
                MarkerType = MarkerType.Circle, MarkerFill = OxyColors.Red, MarkerSize = 4, Title = "Anomaly (|z| > 2.5)"
            };
            for (int i = 0; i < data.Count; i++)
                if (Math.Abs(values[i] - mean) / sd > 2.5)
                    anomalies.Points.Add(new ScatterPoint(data[i].Cycle, values[i]));
            model.Series.Add(anomalies);
        }
        SensorPlot.Model = model;
    }

    private void ShowResult(PredictResponse result, double warn, double crit)
    {
        RulText.Text = result.PredictedRul.ToString("F1", CultureInfo.CurrentCulture);
        StatusText.Text = result.Status;
        var color = result.Status switch
        {
            "Healthy" => (Color)ColorConverter.ConvertFromString("#C8E6C9"),
            "Warning" => (Color)ColorConverter.ConvertFromString("#FFE0B2"),
            "Critical" => (Color)ColorConverter.ConvertFromString("#FFCDD2"),
            _ => (Color)ColorConverter.ConvertFromString("#ECEFF1")
        };
        StatusCard.Background = new SolidColorBrush(color);

        var model = new PlotModel { Title = $"Engine {result.EngineId} - predicted remaining useful life" };
        model.Axes.Add(new LinearAxis { Position = AxisPosition.Bottom, Title = "Cycle" });
        model.Axes.Add(new LinearAxis { Position = AxisPosition.Left, Title = "Predicted RUL (cycles)", Minimum = 0 });

        var line = new LineSeries { Color = OxyColors.DarkSlateBlue, Title = "Predicted RUL" };
        foreach (var p in result.Series) line.Points.Add(new DataPoint(p.Cycle, p.Rul));
        model.Series.Add(line);

        model.Annotations.Add(new LineAnnotation
        {
            Type = LineAnnotationType.Horizontal, Y = warn, Color = OxyColors.Orange,
            LineStyle = LineStyle.Dash, Text = "Warning", TextColor = OxyColors.DarkOrange
        });
        model.Annotations.Add(new LineAnnotation
        {
            Type = LineAnnotationType.Horizontal, Y = crit, Color = OxyColors.Red,
            LineStyle = LineStyle.Dash, Text = "Critical", TextColor = OxyColors.Red
        });
        RulPlot.Model = model;
    }

    private void ResetStatusCard()
    {
        RulText.Text = "-";
        StatusText.Text = "Not predicted yet";
        StatusCard.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#ECEFF1"));
    }

    private void SetMessage(string text) => StatusBar.Text = text;
}
