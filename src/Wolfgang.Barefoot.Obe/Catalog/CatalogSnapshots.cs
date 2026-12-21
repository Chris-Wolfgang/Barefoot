using Wolfgang.Barefoot.Contracts.Catalog;

namespace Wolfgang.Barefoot.Obe.Catalog;

/// <summary>
/// The airports and the resorts the booking site showed, read from one load of the Vacation page
/// and ready for the catalog snapshot endpoints (DESIGN §5, §7; Barefoot#89). Post the airports
/// first, so that every resort's gateway airport exists when the resorts are applied
/// (docs/API-NOTES.md, "Catalogs").
/// </summary>
/// <param name="Airports">The airports.</param>
/// <param name="Resorts">The resorts.</param>
public sealed record CatalogSnapshots(AirportSnapshot Airports, ResortSnapshot Resorts);
