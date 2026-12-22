using System.Globalization;

namespace PeakService.Infrastructure.ExternalServices;

internal sealed record ElevationBand(double? From, double? To) : ICatalogSlice
{
    private const string ElevationPattern =
        "?item p:P2044 ?elevationStatement .\n" +
        "  ?elevationStatement a wikibase:BestRank ; psn:P2044/wikibase:quantityAmount ?elevation .";

    public static ElevationBand Unbounded { get; } = new(From: null, To: null);

    public bool IsUnbounded => From is null && To is null;

    public bool CanSplit(double minimumWidth) => From is { } from && To is { } to && to - from > minimumWidth;

    public IReadOnlyList<ICatalogSlice> Split(IngestionOptions settings)
    {
        if (IsUnbounded)
        {
            return CatalogSlicePlan.ElevationSweep(settings);
        }

        if (!CanSplit(settings.MinElevationBandMeters))
        {
            return [];
        }

        double midpoint = From!.Value + ((To!.Value - From.Value) / 2);

        return [new ElevationBand(From, midpoint), new ElevationBand(midpoint, To)];
    }

    public string SliceClause() => $"{ElevationPattern}\n  {FilterClause()}";

    public string FilterClause() => (From, To) switch
    {
        (null, null) => string.Empty,
        (null, { } to) => $"FILTER(?elevation < {Format(to)})",
        ({ } from, null) => $"FILTER(?elevation >= {Format(from)})",
        ({ } from, { } to) => $"FILTER(?elevation >= {Format(from)} && ?elevation < {Format(to)})"
    };

    public override string ToString() => (From, To) switch
    {
        (null, null) => "Band (-inf, +inf)",
        (null, { } to) => $"Band (-inf, {Format(to)})",
        ({ } from, null) => $"Band [{Format(from)}, +inf)",
        ({ } from, { } to) => $"Band [{Format(from)}, {Format(to)})"
    };

    private static string Format(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
}
