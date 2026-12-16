namespace PeakService.Application.Abstractions;

public sealed record TerrainLookup(IReadOnlyList<int?> Elevations, string? FailureReason)
{
    public bool IsFailed => FailureReason is not null;

    public static TerrainLookup Found(IReadOnlyList<int?> elevations) => new(elevations, FailureReason: null);

    public static TerrainLookup Failed(string reason) => new([], reason);
}
