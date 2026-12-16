namespace PeakService.Domain.Peaks;

public sealed record PeakAltitude(int Meters, AltitudeSource Source)
{
    public static PeakAltitude FromWikidata(int meters) => new(meters, AltitudeSource.Wikidata);

    public static PeakAltitude FromTerrain(int meters) => new(meters, AltitudeSource.Terrain);

    internal PeakAltitude Replacing(PeakAltitude current) =>
        Source == AltitudeSource.Terrain && current.Source == AltitudeSource.Wikidata ? current : this;
}
