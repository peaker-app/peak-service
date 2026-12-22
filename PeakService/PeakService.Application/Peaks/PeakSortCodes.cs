namespace PeakService.Application.Peaks;

public static class PeakSortCodes
{
    private static readonly Dictionary<string, PeakSort> SortsByCode = new(StringComparer.OrdinalIgnoreCase)
    {
        ["altitude-desc"] = PeakSort.AltitudeDesc,
        ["altitude-asc"] = PeakSort.AltitudeAsc,
        ["name-desc"] = PeakSort.NameDesc,
        ["prominence-desc"] = PeakSort.ProminenceDesc
    };

    public static PeakSort Parse(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return PeakSort.Default;
        }

        return SortsByCode.TryGetValue(code.Trim(), out PeakSort sort) ? sort : PeakSort.Unrecognized;
    }
}
