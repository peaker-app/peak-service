namespace PeakService.Application.Abstractions;

public interface ITerrainElevationSource
{
    Task<TerrainLookup> GetAsync(IReadOnlyList<GeoPoint> points, CancellationToken cancellationToken);
}
