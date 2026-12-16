namespace PeakService.Infrastructure.ExternalServices;

internal interface ICatalogSlice
{
    string SliceClause();

    IReadOnlyList<ICatalogSlice> Split(IngestionOptions settings);
}
