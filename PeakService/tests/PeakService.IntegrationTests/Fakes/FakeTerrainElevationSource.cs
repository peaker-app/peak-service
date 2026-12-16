using PeakService.Application.Abstractions;

namespace PeakService.IntegrationTests.Fakes;

internal sealed class FakeTerrainElevationSource : ITerrainElevationSource
{
    public const int DefaultElevation = 1234;

    private int? _elevation = DefaultElevation;
    private string? _failure;

    public List<GeoPoint> ReceivedPoints { get; } = [];

    public int Calls { get; private set; }

    public void Returns(int? elevation)
    {
        _elevation = elevation;
        _failure = null;
    }

    public void Fails(string reason) => _failure = reason;

    public Task<TerrainLookup> GetAsync(IReadOnlyList<GeoPoint> points, CancellationToken cancellationToken)
    {
        Calls++;
        ReceivedPoints.AddRange(points);

        return Task.FromResult(_failure is null
            ? TerrainLookup.Found([.. points.Select(_ => _elevation)])
            : TerrainLookup.Failed(_failure));
    }
}
