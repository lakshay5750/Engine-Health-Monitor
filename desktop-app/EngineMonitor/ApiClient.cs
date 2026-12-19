using System.Net.Http;
using System.Net.Http.Json;

namespace EngineMonitor;

/// <summary>Talks to the Python FastAPI backend.</summary>
public class ApiClient
{
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(30) };

    public string BaseUrl { get; set; } = "http://127.0.0.1:8000";

    public async Task<PredictResponse> PredictAsync(
        int engineId, List<Reading> readings, double warningRul, double criticalRul)
    {
        var request = new PredictRequest
        {
            EngineId = engineId,
            Readings = readings,
            WarningRul = warningRul,
            CriticalRul = criticalRul
        };

        using var response = await _http.PostAsJsonAsync($"{BaseUrl.TrimEnd('/')}/predict", request);
        if (!response.IsSuccessStatusCode)
        {
            string body = await response.Content.ReadAsStringAsync();
            throw new ApiException($"The API returned {(int)response.StatusCode}: {body}");
        }

        var result = await response.Content.ReadFromJsonAsync<PredictResponse>();
        return result ?? throw new ApiException("The API returned an empty response.");
    }
}
