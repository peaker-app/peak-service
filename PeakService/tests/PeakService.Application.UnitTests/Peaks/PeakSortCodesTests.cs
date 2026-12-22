using FluentAssertions;
using PeakService.Application.Peaks;
using PeakService.Domain.Peaks;
using Xunit;

namespace PeakService.Application.UnitTests.Peaks;

public sealed class PeakSortCodesTests
{
    [Theory]
    [InlineData(null, PeakSort.Default)]
    [InlineData("", PeakSort.Default)]
    [InlineData("altitude-desc", PeakSort.AltitudeDesc)]
    [InlineData("ALTITUDE-ASC", PeakSort.AltitudeAsc)]
    [InlineData("name-desc", PeakSort.NameDesc)]
    [InlineData("prominence-desc", PeakSort.ProminenceDesc)]
    [InlineData("height", PeakSort.Unrecognized)]
    public void Parse_TranslatesTheUrlCode(string? code, PeakSort expected)
    {
        PeakSortCodes.Parse(code).Should().Be(expected);
    }

    [Fact]
    public void Validate_WithAnUnrecognizedSort_ReturnsSortInvalid()
    {
        PeakFilter filter = PeakFilter.None with { Sort = PeakSort.Unrecognized };

        filter.Validate().Error.Should().Be(PeakErrors.SortInvalid);
    }
}
