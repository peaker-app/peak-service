using Common.Application.Pagination;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;
using PeakService.Application.Abstractions;
using PeakService.Application.Peaks;
using PeakService.Application.Peaks.ListPeaks;
using PeakService.Application.Peaks.NearbyPeaks;
using PeakService.Domain.Peaks;
using PeakService.Infrastructure.Persistence.Configurations;
using PeakService.Infrastructure.Persistence.ReadModels;

namespace PeakService.Infrastructure.Persistence.Repositories;

internal sealed class PeakCatalogReader(PeakDbContext context) : IPeakCatalogReader
{
    private const string SearchSelectSql =
        """
        SELECT p.id AS "Id",
               p.name AS "Name",
               p.altitude_m AS "AltitudeMeters",
               p.altitude_source AS "AltitudeSource",
               p.prominence_m AS "ProminenceMeters",
               ST_Y(p.location::geometry) AS "Latitude",
               ST_X(p.location::geometry) AS "Longitude",
               p.country_code AS "CountryCode",
               p.region AS "Region",
               p.image_url AS "ImageUrl",
               p.image_author AS "ImageAuthor",
               p.image_license AS "ImageLicense",
               count(*) OVER() AS "TotalCount"
        FROM peaks p, plainto_tsquery('simple', immutable_unaccent(@q)) AS q(query)
        WHERE (p.search_vector @@ q.query
               OR EXISTS (SELECT 1 FROM peak_names pn
                          WHERE pn.peak_id = p.id
                            AND to_tsvector('simple', immutable_unaccent(pn.name)) @@ q.query))
          AND (@ids IS NULL OR p.id = ANY(@ids))
          AND (@country IS NULL OR p.country_code = @country)
          AND (@region IS NULL OR p.region ILIKE @region)
          AND (@min_alt IS NULL OR p.altitude_m >= @min_alt)
          AND (@max_alt IS NULL OR p.altitude_m <= @max_alt)

        """;

    private const string NameOrderSql = "p.name_sort_group ASC, p.name ASC, p.id ASC";

    private static readonly Dictionary<PeakSort, string> SearchSqlBySort = new()
    {
        [PeakSort.Default] = SearchSql("ts_rank(p.search_vector, q.query) DESC, " + NameOrderSql),
        [PeakSort.AltitudeDesc] = SearchSql("p.altitude_m DESC, " + NameOrderSql),
        [PeakSort.AltitudeAsc] = SearchSql("p.altitude_m ASC, " + NameOrderSql),
        [PeakSort.NameDesc] = SearchSql("p.name_sort_group ASC, p.name DESC, p.id ASC"),
        [PeakSort.ProminenceDesc] = SearchSql("p.prominence_m DESC NULLS LAST, p.altitude_m DESC, p.id ASC")
    };

    private const string NearbySelectSql =
        """
        WITH origin AS (
            SELECT ST_SetSRID(ST_MakePoint(@lon, @lat), 4326)::geography AS g
        )
        SELECT p.id AS "Id",
               p.name AS "Name",
               p.altitude_m AS "AltitudeMeters",
               p.altitude_source AS "AltitudeSource",
               ST_Y(p.location::geometry) AS "Latitude",
               ST_X(p.location::geometry) AS "Longitude",
               p.country_code AS "CountryCode",
               p.region AS "Region",
               p.image_url AS "ImageUrl",
               p.image_author AS "ImageAuthor",
               p.image_license AS "ImageLicense",
               ST_Distance(p.location, origin.g) AS "DistanceMeters",
               count(*) OVER() AS "TotalCount"
        FROM peaks p, origin
        WHERE ST_DWithin(p.location, origin.g, @radius)

        """;

    private const string DistanceOrderSql = "p.location <-> origin.g";

    private const string DistanceThenIdSql = DistanceOrderSql + ", p.id ASC";

    private static readonly Dictionary<PeakSort, string> NearbySqlBySort = new()
    {
        [PeakSort.Default] = NearbySql(DistanceOrderSql),
        [PeakSort.AltitudeDesc] = NearbySql("p.altitude_m DESC, " + DistanceThenIdSql),
        [PeakSort.AltitudeAsc] = NearbySql("p.altitude_m ASC, " + DistanceThenIdSql),
        [PeakSort.NameDesc] = NearbySql("p.name_sort_group ASC, p.name DESC, " + DistanceThenIdSql),
        [PeakSort.ProminenceDesc] = NearbySql("p.prominence_m DESC NULLS LAST, p.altitude_m DESC, " + DistanceThenIdSql)
    };

    public async Task<PagedResult<PeakListItemResponse>> ListAsync(
        PeakFilter filter,
        PageRequest page,
        CancellationToken cancellationToken)
    {
        IQueryable<Peak> query = ApplyFilter(context.Peaks.AsNoTracking(), filter);

        int total = await query.CountAsync(cancellationToken);
        List<Peak> peaks = await Order(query, filter.Sort)
            .Skip(page.Skip)
            .Take(page.Size)
            .ToListAsync(cancellationToken);

        return new PagedResult<PeakListItemResponse>([.. peaks.Select(ToListItem)], page.Page, page.Size, total);
    }

    public async Task<PagedResult<PeakListItemResponse>> SearchAsync(
        string query,
        PeakFilter filter,
        PageRequest page,
        CancellationToken cancellationToken)
    {
        List<PeakSearchRow> rows = await context.Database
            .SqlQueryRaw<PeakSearchRow>(SearchSqlBySort[filter.Sort], SearchParameters(query, filter, page))
            .ToListAsync(cancellationToken);

        int total = rows.Count == 0 ? 0 : (int)rows[0].TotalCount;

        return new PagedResult<PeakListItemResponse>([.. rows.Select(ToListItem)], page.Page, page.Size, total);
    }

    public async Task<PagedResult<NearbyPeakResponse>> NearbyAsync(
        Coordinates origin,
        NearbyFilter filter,
        PageRequest page,
        CancellationToken cancellationToken)
    {
        List<PeakNearbyRow> rows = await context.Database
            .SqlQueryRaw<PeakNearbyRow>(NearbySqlBySort[filter.Sort], NearbyParameters(origin, filter.RadiusMeters, page))
            .ToListAsync(cancellationToken);

        int total = rows.Count == 0 ? 0 : (int)rows[0].TotalCount;

        return new PagedResult<NearbyPeakResponse>([.. rows.Select(ToNearby)], page.Page, page.Size, total);
    }

    private static string SearchSql(string orderBy) =>
        SearchSelectSql + "ORDER BY " + orderBy + "\nOFFSET @skip LIMIT @size";

    private static string NearbySql(string orderBy) =>
        NearbySelectSql + "ORDER BY " + orderBy + "\nOFFSET @skip LIMIT @size";

    private static IOrderedQueryable<Peak> Order(IQueryable<Peak> query, PeakSort sort) => sort switch
    {
        PeakSort.AltitudeDesc => ThenByName(query.OrderByDescending(peak => peak.AltitudeMeters)),
        PeakSort.AltitudeAsc => ThenByName(query.OrderBy(peak => peak.AltitudeMeters)),
        PeakSort.NameDesc => query
            .OrderBy(peak => EF.Property<short>(peak, PeakConfiguration.NameSortGroupProperty))
            .ThenByDescending(peak => peak.Name)
            .ThenBy(peak => peak.Id),
        PeakSort.ProminenceDesc => query
            .OrderBy(peak => peak.ProminenceMeters == null)
            .ThenByDescending(peak => peak.ProminenceMeters)
            .ThenByDescending(peak => peak.AltitudeMeters)
            .ThenBy(peak => peak.Id),
        _ => query
            .OrderBy(peak => EF.Property<short>(peak, PeakConfiguration.NameSortGroupProperty))
            .ThenBy(peak => peak.Name)
            .ThenBy(peak => peak.Id)
    };

    private static IOrderedQueryable<Peak> ThenByName(IOrderedQueryable<Peak> ordered) => ordered
        .ThenBy(peak => EF.Property<short>(peak, PeakConfiguration.NameSortGroupProperty))
        .ThenBy(peak => peak.Name)
        .ThenBy(peak => peak.Id);

    private static IQueryable<Peak> ApplyFilter(IQueryable<Peak> query, PeakFilter filter)
    {
        if (filter.Ids is { Count: > 0 } ids)
        {
            query = query.Where(peak => ids.Contains(peak.Id));
        }

        if (!string.IsNullOrWhiteSpace(filter.CountryCode))
        {
            string country = filter.CountryCode.Trim().ToUpperInvariant();
            query = query.Where(peak => peak.CountryCode == country);
        }

        if (!string.IsNullOrWhiteSpace(filter.Region))
        {
            string region = filter.Region;
            query = query.Where(peak => peak.Region != null && EF.Functions.ILike(peak.Region, region));
        }

        if (filter.MinAltitudeMeters is { } min)
        {
            query = query.Where(peak => peak.AltitudeMeters >= min);
        }

        return filter.MaxAltitudeMeters is { } max
            ? query.Where(peak => peak.AltitudeMeters <= max)
            : query;
    }

    private static NpgsqlParameter[] SearchParameters(string query, PeakFilter filter, PageRequest page) =>
    [
        new("q", NpgsqlDbType.Text) { Value = query },
        new("country", NpgsqlDbType.Text) { Value = NormalizeCountry(filter.CountryCode) },
        new("region", NpgsqlDbType.Text) { Value = NullableToDb(filter.Region) },
        new("min_alt", NpgsqlDbType.Integer) { Value = NullableToDb(filter.MinAltitudeMeters) },
        new("max_alt", NpgsqlDbType.Integer) { Value = NullableToDb(filter.MaxAltitudeMeters) },
        new("ids", NpgsqlDbType.Array | NpgsqlDbType.Uuid) { Value = IdsToDb(filter.Ids) },
        new("skip", NpgsqlDbType.Integer) { Value = page.Skip },
        new("size", NpgsqlDbType.Integer) { Value = page.Size }
    ];

    private static NpgsqlParameter[] NearbyParameters(Coordinates origin, double radiusMeters, PageRequest page) =>
    [
        new("lon", NpgsqlDbType.Double) { Value = origin.Longitude },
        new("lat", NpgsqlDbType.Double) { Value = origin.Latitude },
        new("radius", NpgsqlDbType.Double) { Value = radiusMeters },
        new("skip", NpgsqlDbType.Integer) { Value = page.Skip },
        new("size", NpgsqlDbType.Integer) { Value = page.Size }
    ];

    private static object NormalizeCountry(string? country) =>
        string.IsNullOrWhiteSpace(country) ? DBNull.Value : country.Trim().ToUpperInvariant();

    private static object IdsToDb(IReadOnlyCollection<Guid>? ids) =>
        ids is { Count: > 0 } ? ids.ToArray() : DBNull.Value;

    private static object NullableToDb(int? value) => value.HasValue ? value.Value : DBNull.Value;

    private static object NullableToDb(string? value) => value ?? (object)DBNull.Value;

    private static PeakListItemResponse ToListItem(Peak peak) => new(
        peak.Id,
        peak.Name,
        peak.AltitudeMeters,
        peak.AltitudeSource.ToString(),
        peak.ProminenceMeters,
        peak.Coordinates.Latitude,
        peak.Coordinates.Longitude,
        peak.CountryCode,
        peak.Region,
        peak.ImageUrl,
        peak.ImageAuthor,
        peak.ImageLicense);

    private static PeakListItemResponse ToListItem(PeakSearchRow row) => new(
        row.Id,
        row.Name,
        row.AltitudeMeters,
        row.AltitudeSource,
        row.ProminenceMeters,
        row.Latitude,
        row.Longitude,
        row.CountryCode,
        row.Region,
        row.ImageUrl,
        row.ImageAuthor,
        row.ImageLicense);

    private static NearbyPeakResponse ToNearby(PeakNearbyRow row) => new(
        row.Id,
        row.Name,
        row.AltitudeMeters,
        row.AltitudeSource,
        row.Latitude,
        row.Longitude,
        row.CountryCode,
        row.Region,
        row.ImageUrl,
        row.ImageAuthor,
        row.ImageLicense,
        row.DistanceMeters);
}
