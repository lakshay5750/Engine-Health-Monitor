using System.Text.Json.Serialization;

namespace EngineMonitor;

/// <summary>One row of sensor data for one engine cycle.</summary>
public record Reading(
    [property: JsonPropertyName("cycle")] int Cycle,
    [property: JsonPropertyName("sensors")] Dictionary<string, double> Sensors);

public class PredictRequest
{
    [JsonPropertyName("engine_id")] public int EngineId { get; set; }
    [JsonPropertyName("readings")] public List<Reading> Readings { get; set; } = new();
    [JsonPropertyName("warning_rul")] public double WarningRul { get; set; } = 100;
    [JsonPropertyName("critical_rul")] public double CriticalRul { get; set; } = 30;
}

public class SeriesPoint
{
    [JsonPropertyName("cycle")] public int Cycle { get; set; }
    [JsonPropertyName("rul")] public double Rul { get; set; }
}

public class PredictResponse
{
    [JsonPropertyName("engine_id")] public int EngineId { get; set; }
    [JsonPropertyName("cycles_observed")] public int CyclesObserved { get; set; }
    [JsonPropertyName("predicted_rul")] public double PredictedRul { get; set; }
    [JsonPropertyName("status")] public string Status { get; set; } = "";
    [JsonPropertyName("series")] public List<SeriesPoint> Series { get; set; } = new();
}

/// <summary>One line of the fleet summary table.</summary>
public class FleetRow
{
    public int EngineId { get; set; }
    public int Cycles { get; set; }
    public double Rul { get; set; }
    public string Status { get; set; } = "";
}

public class ApiException : Exception
{
    public ApiException(string message) : base(message) { }
}
