using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using PeakService.Application.Abstractions;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace PeakService.Infrastructure.ExternalServices;

internal sealed class OpenTopoDataTerrainElevationSource(HttpClient httpClient) : ITerrainElevationSource
{
    private const string SuccessStatus = "OK";

    public async Task<TerrainLookup> GetAsync(IReadOnlyList<GeoPoint> points, CancellationToken cancellationToken)
    {
        if (points.Count == 0)
        {
            return TerrainLookup.Found([]);
        }

        try
        {
            return await SendAsync(points, cancellationToken);
        }
        catch (Exception exception) when (IsTransient(exception, cancellationToken))
        {
            return TerrainLookup.Failed($"{exception.GetType().Name}: {exception.Message}");
        }
    }

    private async Task<TerrainLookup> SendAsync(IReadOnlyList<GeoPoint> points, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await httpClient.PostAsJsonAsync(
            (Uri?)null, new OpenTopoDataRequest(JoinLocations(points)), cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            return TerrainLookup.Failed($"HTTP {(int)response.StatusCode}");
        }

        OpenTopoDataResponse? payload =
            await response.Content.ReadFromJsonAsync<OpenTopoDataResponse>(cancellationToken);

        return payload is { Status: SuccessStatus }
            ? TerrainLookup.Found([.. payload.Results.Select(result => Round(result.Elevation))])
            : TerrainLookup.Failed($"OpenTopoData answered {payload?.Status ?? "nothing"}: {payload?.Error}");
    }

    private static string JoinLocations(IReadOnlyList<GeoPoint> points) =>
        string.Join('|', points.Select(point => string.Create(
            CultureInfo.InvariantCulture, $"{point.Latitude},{point.Longitude}")));

    private static int? Round(double? elevation) => elevation is { } meters ? (int)Math.Round(meters) : null;

    private static bool IsTransient(Exception exception, CancellationToken cancellationToken) =>
        !cancellationToken.IsCancellationRequested
        && exception is HttpRequestException or TimeoutRejectedException or BrokenCircuitException
            or TaskCanceledException or JsonException or IOException;

    private sealed record OpenTopoDataRequest([property: JsonPropertyName("locations")] string Locations);

    private sealed record OpenTopoDataResponse
    {
        [JsonPropertyName("status")]
        public string? Status { get; init; }

        [JsonPropertyName("error")]
        public string? Error { get; init; }

        [JsonPropertyName("results")]
        public IReadOnlyList<OpenTopoDataResult> Results { get; init; } = [];
    }

    private sealed record OpenTopoDataResult
    {
        [JsonPropertyName("elevation")]
        public double? Elevation { get; init; }
    }
}
