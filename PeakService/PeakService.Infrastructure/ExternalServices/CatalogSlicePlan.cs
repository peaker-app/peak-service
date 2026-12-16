using PeakService.Application.Abstractions;

namespace PeakService.Infrastructure.ExternalServices;

internal static class CatalogSlicePlan
{
    public static IReadOnlyList<ICatalogSlice> Build(IngestionOptions options, PeakSourceCursor cursor) =>
        cursor.IsIncremental
            ? [ElevationBand.Unbounded, .. WithoutElevation(options, [QidSuffixSlice.All])]
            : [.. ElevationSweep(options), .. WithoutElevation(options, QidSuffixSlice.OfLength(options.QidSuffixDigits))];

    public static List<ICatalogSlice> ElevationSweep(IngestionOptions options)
    {
        double minimum = options.MinElevationMeters;
        double maximum = Math.Max(options.MaxElevationMeters, minimum);

        List<ICatalogSlice> bands = [new ElevationBand(From: null, To: minimum)];

        for (double from = minimum; from < maximum; from += options.ElevationBandMeters)
        {
            bands.Add(new ElevationBand(from, Math.Min(from + options.ElevationBandMeters, maximum)));
        }

        bands.Add(new ElevationBand(maximum, To: null));

        return bands;
    }

    private static IReadOnlyList<ICatalogSlice> WithoutElevation(
        IngestionOptions options,
        IReadOnlyList<ICatalogSlice> slices) =>
        options.EstimatesTerrainAltitude ? slices : [];
}
