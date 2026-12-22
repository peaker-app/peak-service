using System.Net;
using Common.API.Responses;
using FluentAssertions;
using PeakService.Application.Peaks.ListPeaks;
using PeakService.IntegrationTests.TestData;
using Xunit;

namespace PeakService.IntegrationTests.Endpoints;

[Collection(PeakServiceCollection.Name)]
public sealed class PeakSortEndpointTests(PeakServiceApiFactory factory)
{
    [Theory]
    [InlineData("altitude-desc", new[] { "Pico Alto", "Pico Medio", "Pico Bajo", "Q123" })]
    [InlineData("altitude-asc", new[] { "Q123", "Pico Bajo", "Pico Medio", "Pico Alto" })]
    [InlineData("name-desc", new[] { "Pico Medio", "Pico Bajo", "Pico Alto", "Q123" })]
    [InlineData("prominence-desc", new[] { "Pico Bajo", "Pico Alto", "Pico Medio", "Q123" })]
    public async Task List_WithASort_OrdersThePeaksByIt(string sort, string[] expected)
    {
        await SeedAsync();

        IReadOnlyList<string> names = await ReadNamesAsync($"/api/peaks?sort={sort}");

        names.Should().Equal(expected);
    }

    [Fact]
    public async Task List_WithoutASort_KeepsTheAlphabeticalOrderWithUnnamedPeaksLast()
    {
        await SeedAsync();

        IReadOnlyList<string> names = await ReadNamesAsync("/api/peaks");

        names.Should().Equal("Pico Alto", "Pico Bajo", "Pico Medio", "Q123");
    }

    [Theory]
    [InlineData("altitude-desc", new[] { "Pico Alto", "Pico Medio", "Pico Bajo" })]
    [InlineData("prominence-desc", new[] { "Pico Bajo", "Pico Alto", "Pico Medio" })]
    public async Task Search_WithASort_OrdersTheMatchesByItInsteadOfRelevance(string sort, string[] expected)
    {
        await SeedAsync();

        IReadOnlyList<string> names = await ReadNamesAsync($"/api/peaks/search?q=pico&sort={sort}");

        names.Should().Equal(expected);
    }

    [Theory]
    [InlineData("/api/peaks?sort=height")]
    [InlineData("/api/peaks/search?q=pico&sort=height")]
    public async Task Sort_Unknown_ReturnsBadRequest(string path)
    {
        HttpResponseMessage response = await factory.CreateClient().GetAsync(path);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    private async Task SeedAsync()
    {
        await factory.ResetAsync();
        await factory.SeedAsync(
            TestPeaks.Create("Pico Medio", 42.10, 0.10, 2000),
            TestPeaks.Create("Pico Alto", 42.20, 0.20, 3000, prominenceMeters: 900),
            TestPeaks.Create("Pico Bajo", 42.30, 0.30, 1000, prominenceMeters: 950),
            TestPeaks.Create("Q123", 42.40, 0.40, 500));
    }

    private async Task<IReadOnlyList<string>> ReadNamesAsync(string path)
    {
        HttpResponseMessage response = await factory.CreateClient().GetAsync(path);
        PagedResponse<PeakListItemResponse>? body = await response.ReadAsync<PagedResponse<PeakListItemResponse>>();

        return [.. body!.Items.Select(item => item.Name)];
    }
}
