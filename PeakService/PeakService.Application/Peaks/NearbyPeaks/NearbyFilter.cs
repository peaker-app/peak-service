using Common.Domain.Results;
using PeakService.Domain.Peaks;

namespace PeakService.Application.Peaks.NearbyPeaks;

public sealed record NearbyFilter(double RadiusMeters, PeakSort Sort = PeakSort.Default)
{
    public Result Validate()
    {
        if (Sort is PeakSort.Unrecognized)
        {
            return Result.Failure(PeakErrors.SortInvalid);
        }

        return RadiusMeters is <= 0 or > NearbySearchLimits.MaxRadiusMeters or double.NaN
            ? Result.Failure(PeakErrors.RadiusOutOfRange)
            : Result.Success();
    }
}
