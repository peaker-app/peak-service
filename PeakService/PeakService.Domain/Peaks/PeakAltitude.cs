namespace PeakService.Domain.Peaks;

public sealed record PeakAltitude(int Meters, AltitudeSource Source)
{
    public const int MaxPlausibleMeters = 8849;

    public bool IsPlausible => Meters <= MaxPlausibleMeters;

    public static PeakAltitude FromWikidata(int meters) => new(meters, AltitudeSource.Wikidata);

    public static PeakAltitude FromTerrain(int meters) => new(meters, AltitudeSource.Terrain);

    internal PeakAltitude Replacing(PeakAltitude current) =>
        Source == AltitudeSource.Terrain && current is { Source: AltitudeSource.Wikidata, IsPlausible: true }
            ? current
            : this;
}
