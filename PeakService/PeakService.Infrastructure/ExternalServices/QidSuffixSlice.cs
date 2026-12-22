using System.Globalization;

namespace PeakService.Infrastructure.ExternalServices;

internal sealed record QidSuffixSlice(string Suffix) : ICatalogSlice
{
    private const string ExactMarker = "Q";
    private const string WithoutElevationFilter = "FILTER NOT EXISTS { ?item p:P2044/psn:P2044 [] }";

    public static QidSuffixSlice All { get; } = new(string.Empty);

    public static List<ICatalogSlice> OfLength(int digits) =>
    [
        .. Enumerable.Range(0, (int)Math.Pow(10, digits))
            .Select(number => new QidSuffixSlice(number.ToString($"D{digits}", CultureInfo.InvariantCulture)))
    ];

    public IReadOnlyList<ICatalogSlice> Split(IngestionOptions settings)
    {
        if (Suffix.Length == 0)
        {
            return OfLength(settings.QidSuffixDigits);
        }

        if (Suffix.StartsWith(ExactMarker, StringComparison.Ordinal) || Suffix.Length >= settings.MaxQidSuffixDigits)
        {
            return [];
        }

        return
        [
            .. Enumerable.Range(0, 10).Select(digit => new QidSuffixSlice($"{digit}{Suffix}")),
            new QidSuffixSlice($"{ExactMarker}{Suffix}")
        ];
    }

    public string SliceClause() =>
        Suffix.Length == 0
            ? WithoutElevationFilter
            : $"{WithoutElevationFilter}\n  FILTER(STRENDS(STR(?item), \"{Suffix}\"))";

    public override string ToString() =>
        Suffix.Length == 0 ? "Peaks without elevation" : $"Peaks without elevation ending in {Suffix}";
}
