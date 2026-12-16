using Common.API.Responses;
using FluentAssertions;
using PeakService.Application.Peaks.GetPeakById;
using PeakService.Application.Peaks.ListPeaks;
using PeakService.Application.Peaks.NearbyPeaks;
using PeakService.Domain.Peaks;
using PeakService.IntegrationTests.TestData;
using Xunit;

namespace PeakService.IntegrationTests.Endpoints;

[Collection(PeakServiceCollection.Name)]
public sealed class AltitudeSourceEndpointTests(PeakServiceApiFactory factory)
{
    private const string Terrain = nameof(AltitudeSource.Terrain);
    private const string Wikidata = nameof(AltitudeSource.Wikidata);

    [Fact]
    public async Task GetById_EstimatedPeak_ReportsTheTerrainAsItsAltitudeSource()
    {
        Peak peak = await SeedEstimatedAsync();

        PeakDetailResponse? body = await GetAsync<PeakDetailResponse>($"/api/peaks/{peak.Id}");

        body!.AltitudeSource.Should().Be(Terrain);
    }

    [Fact]
    public async Task List_ReportsTheAltitudeSourceOfEachPeak()
    {
        await SeedEstimatedAsync();

        PagedResponse<PeakListItemResponse>? body = await GetAsync<PagedResponse<PeakListItemResponse>>("/api/peaks");

        body!.Items.Select(item => (item.Name, item.AltitudeSource))
            .Should().BeEquivalentTo([("Aneto", Wikidata), ("Tuca de Mulleres", Terrain)]);
    }

    [Fact]
    public async Task Search_ReportsTheAltitudeSource()
    {
        await SeedEstimatedAsync();

        PagedResponse<PeakListItemResponse>? body =
            await GetAsync<PagedResponse<PeakListItemResponse>>("/api/peaks/search?q=mulleres");

        body!.Items.Should().ContainSingle().Which.AltitudeSource.Should().Be(Terrain);
    }

    [Fact]
    public async Task Nearby_ReportsTheAltitudeSource()
    {
        await SeedEstimatedAsync();

        PagedResponse<NearbyPeakResponse>? body =
            await GetAsync<PagedResponse<NearbyPeakResponse>>("/api/peaks/nearby?lat=42.62&lon=0.72&radius=1000");

        body!.Items.Should().ContainSingle().Which.AltitudeSource.Should().Be(Terrain);
    }

    private async Task<Peak> SeedEstimatedAsync()
    {
        Peak estimated = TestPeaks.Estimated("Tuca de Mulleres", 42.6203, 0.7262, 3010);

        await factory.ResetAsync();
        await factory.SeedAsync(TestPeaks.Create("Aneto", 42.6316, 0.6577, 3404), estimated);

        return estimated;
    }

    private async Task<T?> GetAsync<T>(string uri)
    {
        HttpResponseMessage response = await factory.CreateClient().GetAsync(uri);

        return await response.ReadAsync<T>();
    }
}
