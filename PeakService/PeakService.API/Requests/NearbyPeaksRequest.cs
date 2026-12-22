using Common.Application.Pagination;
using PeakService.Application.Peaks;
using PeakService.Application.Peaks.NearbyPeaks;
using PeakService.Domain.Peaks;

namespace PeakService.API.Requests;

public sealed record NearbyPeaksRequest
{
    public double? Lat { get; init; }

    public double? Lon { get; init; }

    public double? Radius { get; init; }

    public int? Page { get; init; }

    public int? Size { get; init; }

    public string? Sort { get; init; }

    public NearbyPeaksQuery ToQuery() => new(
        Lat ?? double.NaN,
        Lon ?? double.NaN,
        new NearbyFilter(Radius ?? NearbySearchLimits.DefaultRadiusMeters, PeakSortCodes.Parse(Sort)),
        new PageRequest(Page ?? PageRequest.MinPage, Size ?? PageRequest.DefaultSize));
}
