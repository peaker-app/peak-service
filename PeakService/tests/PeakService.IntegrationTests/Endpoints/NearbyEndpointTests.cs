using PeakService.Domain.Peaks;
using System.Globalization;
using System.Net;
using Common.API.Responses;
using FluentAssertions;
using PeakService.Application.Peaks.NearbyPeaks;
using PeakService.IntegrationTests.TestData;
using Xunit;

namespace PeakService.IntegrationTests.Endpoints;

[Collection(PeakServiceCollection.Name)]
public sealed class NearbyEndpointTests(PeakServiceApiFactory factory)
{
    [Fact]
    public async Task Nearby_ReturnsPeaksWithinRadiusOrderedByDistance()
    {
        await factory.ResetAsync();
        await factory.SeedAsync(
            TestPeaks.Create("Near", 42.64, 0.66),
            TestPeaks.Create("Mid", 42.80, 0.90),
            TestPeaks.Create("Far", 43.60, 2.10));

        HttpResponseMessage response = await factory.CreateClient()
            .GetAsync("/api/peaks/nearby?lat=42.63&lon=0.65&radius=50000");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        PagedResponse<NearbyPeakResponse>? body = await response.ReadAsync<PagedResponse<NearbyPeakResponse>>();
        body!.Items.Select(item => item.Name).Should().ContainInOrder("Near", "Mid");
        body.Items.Should().NotContain(item => item.Name == "Far");
        body.Items.Should().BeInAscendingOrder(item => item.DistanceMeters);
    }

    [Fact]
    public async Task Nearby_SortedByAltitude_PutsTheHighestFirstInsteadOfTheClosest()
    {
        await factory.ResetAsync();
        await factory.SeedAsync(
            TestPeaks.Create("Near Low", 42.64, 0.66, 1500),
            TestPeaks.Create("Mid High", 42.80, 0.90, 3400),
            TestPeaks.Create("Far Medium", 43.30, 1.20, 2500));

        HttpResponseMessage response = await factory.CreateClient()
            .GetAsync("/api/peaks/nearby?lat=42.63&lon=0.65&radius=100000&sort=altitude-desc");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        PagedResponse<NearbyPeakResponse>? body = await response.ReadAsync<PagedResponse<NearbyPeakResponse>>();
        body!.Items.Select(item => item.Name).Should().Equal("Mid High", "Far Medium", "Near Low");
    }

    [Fact]
    public async Task Nearby_WithAnUnknownSort_ReturnsBadRequest()
    {
        await factory.ResetAsync();

        HttpResponseMessage response = await factory.CreateClient()
            .GetAsync("/api/peaks/nearby?lat=42.63&lon=0.65&sort=height");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Nearby_CarriesTheImageUrl()
    {
        await factory.ResetAsync();
        await factory.SeedAsync(
            TestPeaks.Create("Near", 42.64, 0.66, imageUrl: "https://commons.wikimedia.org/photo.jpg"));

        HttpResponseMessage response = await factory.CreateClient()
            .GetAsync("/api/peaks/nearby?lat=42.63&lon=0.65&radius=50000");

        PagedResponse<NearbyPeakResponse>? body = await response.ReadAsync<PagedResponse<NearbyPeakResponse>>();
        body!.Items.Should().ContainSingle()
            .Which.ImageUrl.Should().Be("https://commons.wikimedia.org/photo.jpg");
    }

    [Fact]
    public async Task Nearby_WithRadiusAboveMaximum_ReturnsBadRequest()
    {
        await factory.ResetAsync();

        double beyondMaximum = NearbySearchLimits.MaxRadiusMeters + 1;

        HttpResponseMessage response = await factory.CreateClient().GetAsync(
            $"/api/peaks/nearby?lat=42.63&lon=0.65&radius={beyondMaximum.ToString(CultureInfo.InvariantCulture)}");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Nearby_WithoutARadius_UsesTheDefaultInsteadOfFailing()
    {
        await factory.ResetAsync();
        await factory.SeedAsync(TestPeaks.Create("Aneto", 42.63, 0.65));

        HttpResponseMessage response = await factory.CreateClient()
            .GetAsync("/api/peaks/nearby?lat=42.63&lon=0.65");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Nearby_WithInvalidLatitude_ReturnsBadRequest()
    {
        await factory.ResetAsync();

        HttpResponseMessage response = await factory.CreateClient()
            .GetAsync("/api/peaks/nearby?lat=91&lon=0.65&radius=5000");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
