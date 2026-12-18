using System.Net;
using FluentAssertions;
using PeakService.Application.Abstractions;
using PeakService.Infrastructure.ExternalServices;
using PeakService.IntegrationTests.Fakes;
using Xunit;

namespace PeakService.IntegrationTests.Ingestion;

public sealed class OpenTopoDataTerrainElevationSourceTests
{
    private static readonly GeoPoint Aneto = new(42.6316, 0.6577);
    private static readonly GeoPoint OpenSea = new(40.0, -30.0);

    private const string TwoResults =
        """
        {"results":[
          {"dataset":"mapzen","elevation":3361.6,"location":{"lat":42.6316,"lng":0.6577}},
          {"dataset":"mapzen","elevation":null,"location":{"lat":40.0,"lng":-30.0}}
        ],"status":"OK"}
        """;

    [Fact]
    public async Task GetAsync_ReturnsOneRoundedElevationPerPointInOrder()
    {
        TerrainLookup lookup = await LookupAsync(StubHttpMessageHandler.WithBodies(TwoResults));

        lookup.Elevations.Should().Equal(3362, null);
    }

    [Fact]
    public async Task GetAsync_SendsEveryPointAsLatitudeAndLongitude()
    {
        StubHttpMessageHandler handler = StubHttpMessageHandler.WithBodies(TwoResults);

        await LookupAsync(handler);

        handler.ReceivedQueries[0].Should().Contain("42.6316,0.6577|40,-30");
    }

    [Fact]
    public async Task GetAsync_SendsTheBodyWithItsLengthBecauseOpenTopoDataIgnoresChunkedBodies()
    {
        StubHttpMessageHandler handler = StubHttpMessageHandler.WithBodies(TwoResults);

        await LookupAsync(handler);

        handler.ReceivedContentLengths[0].Should().BePositive();
    }

    [Fact]
    public async Task GetAsync_WhenTheRequestIsRejected_ReportsWhatOpenTopoDataSaid()
    {
        TerrainLookup lookup = await LookupAsync(new StubHttpMessageHandler(new StubbedResponse(
            HttpStatusCode.BadRequest, """{"error":"No locations provided.","status":"INVALID_REQUEST"}""")));

        lookup.FailureReason.Should().Contain("400").And.Contain("No locations provided.");
    }

    [Fact]
    public async Task GetAsync_WhenTheServerFails_ReportsTheFailure()
    {
        TerrainLookup lookup = await LookupAsync(
            new StubHttpMessageHandler(StubbedResponse.Status(HttpStatusCode.ServiceUnavailable)));

        lookup.FailureReason.Should().Contain("503");
    }

    [Fact]
    public async Task GetAsync_WhenTheRequestIsRejected_ReportsTheServerError()
    {
        TerrainLookup lookup = await LookupAsync(StubHttpMessageHandler.WithBodies(
            """{"status":"INVALID_REQUEST","error":"Too many locations"}"""));

        lookup.FailureReason.Should().Contain("Too many locations");
    }

    [Fact]
    public async Task GetAsync_WithoutPoints_DoesNotCallTheServer()
    {
        StubHttpMessageHandler handler = StubHttpMessageHandler.WithBodies(TwoResults);

        TerrainLookup lookup = await Source(handler).GetAsync([], CancellationToken.None);

        lookup.Elevations.Should().BeEmpty();
        handler.ReceivedUris.Should().BeEmpty();
    }

    private static Task<TerrainLookup> LookupAsync(StubHttpMessageHandler handler) =>
        Source(handler).GetAsync([Aneto, OpenSea], CancellationToken.None);

    private static OpenTopoDataTerrainElevationSource Source(StubHttpMessageHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("http://opentopodata:5000/v1/mapzen") });
}
