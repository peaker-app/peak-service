using PeakService.Domain.Peaks;

namespace PeakService.IntegrationTests.TestData;

internal static class TestPeaks
{
    public static Peak Create(
        string name,
        double latitude,
        double longitude,
        int altitudeMeters = 3000,
        string? countryCode = "ES",
        string? region = "Huesca",
        Guid? rangeId = null,
        IReadOnlyList<PeakNameDraft>? alternativeNames = null,
        string? imageUrl = null,
        int? prominenceMeters = null) =>
        Peak.Create(new PeakDraft(
            new PeakSourceData(
                NewWikidataId(),
                name,
                PeakAltitude.FromWikidata(altitudeMeters),
                prominenceMeters,
                Coordinates.Create(latitude, longitude).Value,
                countryCode,
                region,
                SourceRevision: null,
                imageUrl),
            rangeId,
            alternativeNames ?? [])).Value;

    public static Peak Estimated(string name, double latitude, double longitude, int altitudeMeters) =>
        Peak.Create(new PeakDraft(
            new PeakSourceData(
                NewWikidataId(),
                name,
                PeakAltitude.FromTerrain(altitudeMeters),
                ProminenceMeters: null,
                Coordinates.Create(latitude, longitude).Value,
                CountryCode: "ES",
                Region: "Huesca",
                SourceRevision: null),
            RangeId: null,
            AlternativeNames: [])).Value;

    private static string NewWikidataId() => $"Q{Guid.NewGuid():N}"[..12];
}
