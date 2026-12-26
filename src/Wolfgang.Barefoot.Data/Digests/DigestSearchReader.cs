using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Entities;

namespace Wolfgang.Barefoot.Data.Digests;

/// <summary>
/// Reads a search as one run took it, for the search's digest (DESIGN §4 and §9).
/// </summary>
internal sealed class DigestSearchReader
{
    private readonly BarefootDbContext _context;



    /// <summary>
    /// Makes a reader over a context.
    /// </summary>
    /// <param name="context">The database session to read through.</param>
    public DigestSearchReader(BarefootDbContext context)
    {
        _context = context;
    }



    /// <summary>
    /// The search as the run took it, or <see langword="null"/> when it is not part of the run.
    /// </summary>
    /// <param name="runId">The run.</param>
    /// <param name="searchId">The search.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    public async Task<DigestSearch?> ReadAsync
    (
        Guid runId,
        Guid searchId,
        CancellationToken cancellationToken
    )
    {
        var part = await _context
            .MatrixRuns
            .AsNoTracking()
            .SingleOrDefaultAsync(stored => stored.RunId == runId && stored.SearchMatrixId == searchId, cancellationToken)
            .ConfigureAwait(false);

        if (part is null)
        {
            return null;
        }

        var search = await _context
            .SearchMatrices
            .AsNoTracking()
            .SingleAsync(stored => stored.Id == searchId, cancellationToken)
            .ConfigureAwait(false);
        var filters = await ReadFiltersAsync(searchId, cancellationToken).ConfigureAwait(false);
        var owner = await ReadOwnerAsync(search.OwnerId, cancellationToken).ConfigureAwait(false);

        return new DigestSearch
        {
            SearchId = search.Id,
            SearchRunId = part.Id,
            SearchVersion = search.Version,
            Name = search.Name,
            OwnerId = search.OwnerId,
            OwnerAddress = owner.Address,
            OwnerTimeZoneId = owner.TimeZoneId,
            ExtraAddresses = await ReadExtraAddressesAsync(searchId, cancellationToken).ConfigureAwait(false),
            RunStartedUtc = await ReadStartAsync(runId, cancellationToken).ConfigureAwait(false),
            FirstCheckIn = part.FirstCheckIn,
            LastCheckIn = part.LastCheckIn,
            SkipReason = part.SkipReason,
            NightCount = search.NightCount,
            AdultCount = search.AdultCount,
            ChildCount = search.ChildCount,
            InfantCount = search.InfantCount,
            DepartureAirportCodes = search.IncludeFlights
                ? await ReadAirportCodesAsync(searchId, cancellationToken).ConfigureAwait(false)
                : [],
            Cabin = search.IncludeFlights ? search.Cabin : null,
            Levels = filters[VocabularyKind.RoomLevel].ToList(),
            Views = filters[VocabularyKind.RoomView].ToList(),
            Types = filters[VocabularyKind.RoomType].ToList(),
            RequiredFeatures = filters[VocabularyKind.RoomFeature].ToList(),
            MaxTotalAmount = search.MaxTotalAmount,
            MaxDriveMinutes = search.MaxDriveMinutes,
            MaxFlightMinutes = search.MaxFlightMinutes,
            MaxStopCount = search.MaxStopCount,
            Resorts = await ReadResortsAsync(part, cancellationToken).ConfigureAwait(false),
        };
    }



    private Task<DateTimeOffset> ReadStartAsync(Guid runId, CancellationToken cancellationToken)
    {
        return _context
            .Runs
            .AsNoTracking()
            .Where(run => run.Id == runId)
            .Select(run => run.StartedUtc)
            .SingleAsync(cancellationToken);
    }



    private Task<Owner> ReadOwnerAsync(Guid ownerId, CancellationToken cancellationToken)
    {
        return _context
            .AppUsers
            .AsNoTracking()
            .Where(user => user.Oid == ownerId)
            .Select(user => new Owner { Address = user.Email, TimeZoneId = user.TimeZoneId })
            .SingleAsync(cancellationToken);
    }



    private async Task<List<string>> ReadExtraAddressesAsync(Guid searchId, CancellationToken cancellationToken)
    {
        var addresses = await _context
            .SearchRecipients
            .AsNoTracking()
            .Where(link => link.SearchMatrixId == searchId)
            .Join
            (
                _context.Recipients,
                link => link.RecipientId,
                recipient => recipient.Id,
                (_, recipient) => recipient.Address
            )
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return addresses
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }



    private async Task<List<string>> ReadAirportCodesAsync(Guid searchId, CancellationToken cancellationToken)
    {
        var codes = await _context
            .SearchDepartureAirports
            .AsNoTracking()
            .Where(link => link.SearchMatrixId == searchId)
            .Join
            (
                _context.Airports,
                link => link.AirportId,
                airport => airport.Id,
                (_, airport) => airport.Code
            )
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return codes
            .Order(StringComparer.Ordinal)
            .ToList();
    }



    /// <summary>
    /// The digest filters of the search by kind, each kind's values in the order of their names.
    /// </summary>
    private async Task<ILookup<VocabularyKind, NamedValue>> ReadFiltersAsync(Guid searchId, CancellationToken cancellationToken)
    {
        var values = await _context
            .SearchRoomFilters
            .AsNoTracking()
            .Where(filter => filter.SearchMatrixId == searchId)
            .Join
            (
                _context.VocabularyValues,
                filter => filter.VocabularyValueId,
                value => value.Id,
                (_, value) => value
            )
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return values
            .OrderBy(value => value.Value, StringComparer.OrdinalIgnoreCase)
            .ToLookup(value => value.Kind, value => new NamedValue(value.Id, value.Value));
    }



    /// <summary>
    /// The resorts of the search, each with whether the run planned lookups for it.
    /// </summary>
    private async Task<List<DigestSearchResort>> ReadResortsAsync(MatrixRun part, CancellationToken cancellationToken)
    {
        var resorts = await _context
            .SearchResorts
            .AsNoTracking()
            .Where(link => link.SearchMatrixId == part.SearchMatrixId)
            .Join
            (
                _context.Resorts,
                link => link.ResortId,
                resort => resort.Id,
                (_, resort) => resort
            )
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var lookedUp = await _context
            .SearchItems
            .AsNoTracking()
            .Where(item => item.MatrixRunId == part.Id)
            .Join
            (
                _context.SearchRequests,
                item => item.SearchRequestId,
                request => request.Id,
                (_, request) => request.ResortId
            )
            .Distinct()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return resorts
            .OrderBy(resort => resort.Name, StringComparer.OrdinalIgnoreCase)
            .Select
            (
                resort => new DigestSearchResort
                (
                    resort.Id,
                    resort.Code,
                    resort.Name,
                    resort.ShortName,
                    resort.DriveMinutes,
                    lookedUp.Contains(resort.Id)
                )
            )
            .ToList();
    }



    /// <summary>
    /// What a digest needs of the owner of a search.
    /// </summary>
    private sealed class Owner
    {
        public required string Address { get; init; }

        public string? TimeZoneId { get; init; }
    }
}
