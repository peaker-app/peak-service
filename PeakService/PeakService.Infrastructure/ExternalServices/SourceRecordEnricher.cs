using Microsoft.Extensions.Options;
using PeakService.Application.Abstractions;
using PeakService.Domain.Peaks;

namespace PeakService.Infrastructure.ExternalServices;

internal sealed class SourceRecordEnricher(
    IImageAttributionSource attributionSource,
    ITerrainElevationSource terrainSource,
    IOptions<IngestionOptions> options)
{
    public async Task<PeakSourcePartition> EnrichAsync(
        IReadOnlyList<PeakSourceRecord> records,
        CancellationToken cancellationToken)
    {
        List<PeakSourceRecord> enriched = [.. records];
        string? failure = await EstimateAltitudesAsync(enriched, cancellationToken);

        return failure is null
            ? PeakSourcePartition.Loaded(await CreditAsync(enriched, cancellationToken))
            : PeakSourcePartition.Failed(failure);
    }

    private async Task<string?> EstimateAltitudesAsync(List<PeakSourceRecord> records, CancellationToken cancellationToken)
    {
        if (!options.Value.EstimatesTerrainAltitude)
        {
            return null;
        }

        int[] missing = [.. Enumerable.Range(0, records.Count).Where(index => records[index].AltitudeMeters is null)];

        foreach (int[] batch in missing.Chunk(options.Value.TerrainBatchSize))
        {
            TerrainLookup lookup = await terrainSource.GetAsync(
                [.. batch.Select(index => new GeoPoint(records[index].Latitude, records[index].Longitude))],
                cancellationToken);

            if (lookup.IsFailed)
            {
                return $"Terrain altitude for {batch.Length} peaks could not be estimated. {lookup.FailureReason}";
            }

            ApplyEstimates(records, batch, lookup.Elevations);
        }

        return null;
    }

    private static void ApplyEstimates(List<PeakSourceRecord> records, int[] batch, IReadOnlyList<int?> elevations)
    {
        for (int position = 0; position < batch.Length; position++)
        {
            if (elevations.ElementAtOrDefault(position) is > 0 and <= PeakAltitude.MaxPlausibleMeters and { } meters)
            {
                records[batch[position]] = records[batch[position]] with
                {
                    AltitudeMeters = meters,
                    AltitudeSource = AltitudeSource.Terrain
                };
            }
        }
    }

    private async Task<IReadOnlyList<PeakSourceRecord>> CreditAsync(
        List<PeakSourceRecord> records,
        CancellationToken cancellationToken)
    {
        string[] imageUrls = [.. records.Select(record => record.ImageUrl).OfType<string>().Distinct(StringComparer.Ordinal)];

        if (imageUrls.Length == 0)
        {
            return records;
        }

        IReadOnlyDictionary<string, PeakImageAttribution> attributions =
            await attributionSource.GetAsync(imageUrls, cancellationToken);

        return [.. records.Select(record => WithAttribution(record, attributions))];
    }

    private static PeakSourceRecord WithAttribution(
        PeakSourceRecord record,
        IReadOnlyDictionary<string, PeakImageAttribution> attributions) =>
        record.ImageUrl is { } url && attributions.TryGetValue(url, out PeakImageAttribution? attribution)
            ? record with { Attribution = attribution }
            : record;
}
