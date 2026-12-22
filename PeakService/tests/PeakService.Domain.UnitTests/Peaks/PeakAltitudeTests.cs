using Common.Domain.Results;
using FluentAssertions;
using PeakService.Domain.Peaks;
using PeakService.Domain.UnitTests.TestData;
using Xunit;

namespace PeakService.Domain.UnitTests.Peaks;

public sealed class PeakAltitudeTests
{
    private static readonly PeakAltitude Estimated = PeakAltitude.FromTerrain(2310);
    private static readonly PeakAltitude Documented = PeakAltitude.FromWikidata(3404);

    [Fact]
    public void Create_WithoutAltitude_ReturnsAltitudeUnknown()
    {
        Result<Peak> result = Peak.Create(Draft(altitude: null));

        result.Error.Should().Be(PeakErrors.AltitudeUnknown);
    }

    [Fact]
    public void Create_WithTerrainAltitude_KeepsItAsEstimated()
    {
        Peak peak = Peak.Create(Draft(Estimated)).Value;

        peak.Altitude.Should().Be(Estimated);
    }

    [Fact]
    public void UpdateFromSource_WithoutAltitude_KeepsTheStoredOneUnchanged()
    {
        Peak peak = Peak.Create(Draft(Estimated)).Value;

        Result<PeakUpdateOutcome> result = peak.UpdateFromSource(Source(altitude: null), []);

        result.Value.Should().Be(PeakUpdateOutcome.Unchanged);
        peak.Altitude.Should().Be(Estimated);
    }

    [Fact]
    public void UpdateFromSource_WithTerrainAltitude_NeverReplacesADocumentedOne()
    {
        Peak peak = Peak.Create(Draft(Documented)).Value;

        Result<PeakUpdateOutcome> result = peak.UpdateFromSource(Source(Estimated), []);

        result.Value.Should().Be(PeakUpdateOutcome.Unchanged);
        peak.Altitude.Should().Be(Documented);
    }

    [Fact]
    public void UpdateFromSource_WithDocumentedAltitude_ReplacesTheEstimatedOne()
    {
        Peak peak = Peak.Create(Draft(Estimated)).Value;

        Result<PeakUpdateOutcome> result = peak.UpdateFromSource(Source(Documented), []);

        result.Value.Should().Be(PeakUpdateOutcome.Updated);
        peak.Altitude.Should().Be(Documented);
    }

    [Theory]
    [InlineData(8849, true)]
    [InlineData(8850, false)]
    [InlineData(14025, false)]
    public void IsPlausible_IsCappedAtTheHeightOfEverest(int meters, bool expected)
    {
        PeakAltitude.FromWikidata(meters).IsPlausible.Should().Be(expected);
    }

    [Fact]
    public void UpdateFromSource_WithTerrainAltitude_ReplacesAnImplausibleDocumentedOne()
    {
        Peak peak = Peak.Create(Draft(PeakAltitude.FromWikidata(14025))).Value;

        Result<PeakUpdateOutcome> result = peak.UpdateFromSource(Source(Estimated), []);

        result.Value.Should().Be(PeakUpdateOutcome.Updated);
        peak.Altitude.Should().Be(Estimated);
    }

    [Fact]
    public void UpdateFromSource_WithTheNormalizedValue_FixesAnAltitudeStoredInFeet()
    {
        Peak peak = Peak.Create(Draft(PeakAltitude.FromWikidata(14025))).Value;

        Result<PeakUpdateOutcome> result = peak.UpdateFromSource(Source(PeakAltitude.FromWikidata(4275)), []);

        result.Value.Should().Be(PeakUpdateOutcome.Updated);
        peak.AltitudeMeters.Should().Be(4275);
    }

    [Fact]
    public void UpdateFromSource_WithTheSameEstimate_ReturnsUnchanged()
    {
        Peak peak = Peak.Create(Draft(Estimated)).Value;

        Result<PeakUpdateOutcome> result = peak.UpdateFromSource(Source(Estimated), []);

        result.Value.Should().Be(PeakUpdateOutcome.Unchanged);
    }

    private static PeakDraft Draft(PeakAltitude? altitude) => PeakDrafts.Valid() with { Source = Source(altitude) };

    private static PeakSourceData Source(PeakAltitude? altitude) => PeakDrafts.Source() with { Altitude = altitude };
}
