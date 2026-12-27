using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Settings;

namespace Wolfgang.Barefoot.Data.Settings;

/// <summary>
/// The stored settings, from the <c>setting</c> table (ADR 0011 §2, §4 and §5). Every read is one
/// statement and tracks nothing. A change is checked against the version the caller read, and the
/// row's concurrency token refuses a change that lost a race.
/// </summary>
public sealed class SettingStore : ISettingStore
{
    private readonly BarefootDbContext _context;



    /// <summary>
    /// Makes the store on <paramref name="context"/>.
    /// </summary>
    /// <param name="context">The unit of work of the request.</param>
    public SettingStore(BarefootDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }



    /// <inheritdoc />
    public async Task<SettingGeneration> ProbeAsync(CancellationToken cancellationToken)
    {
        // One group over the whole table: the count and the newest change in one statement.
        // An empty table gives no group.
        var probe = await _context
            .Settings
            .GroupBy(_ => 1)
            .Select
            (
                all => new
                {
                    Count = all.Count(),
                    LastUpdatedUtc = all.Max(setting => setting.UpdatedUtc),
                }
            )
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return probe is null
            ? new SettingGeneration(0, LastUpdatedUtc: null)
            : new SettingGeneration(probe.Count, probe.LastUpdatedUtc);
    }



    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, string>> ReadAllAsync(CancellationToken cancellationToken)
    {
        return await _context
            .Settings
            .AsNoTracking()
            .ToDictionaryAsync
            (
                setting => setting.Key,
                setting => setting.Value,
                StringComparer.Ordinal,
                cancellationToken
            )
            .ConfigureAwait(false);
    }



    /// <inheritdoc />
    public async Task<IReadOnlyList<StoredSetting>> ReadStoredAsync(CancellationToken cancellationToken)
    {
        // The person who changed a value is a foreign key, so the join loses no row.
        return await _context
            .Settings
            .AsNoTracking()
            .Join
            (
                _context.AppUsers,
                setting => setting.UpdatedByUserId,
                user => user.Oid,
                (setting, user) => new StoredSetting
                (
                    setting.Key,
                    setting.Value,
                    setting.Version,
                    setting.UpdatedUtc,
                    user.DisplayName
                )
            )
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }



    /// <inheritdoc />
    /// <exception cref="DbUpdateException">The save failed for a reason other than a lost race.</exception>
    public async Task<bool> SaveAsync
    (
        string key,
        long version,
        string value,
        Guid updatedBy,
        DateTimeOffset updatedUtc,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(value);

        var row = await FindAsync(key, cancellationToken).ConfigureAwait(false);

        if (version == 0)
        {
            if (row is not null)
            {
                return false;
            }

            var added = new Setting
            {
                Key = key,
                Value = value,
                UpdatedUtc = updatedUtc,
                UpdatedByUserId = updatedBy,
            };

            // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
            await _context
                .Settings
                .AddAsync(added, cancellationToken)
                .ConfigureAwait(false);
        }
        else
        {
            if (row is null || row.Version != version)
            {
                return false;
            }

            row.Value = value;
            row.UpdatedUtc = updatedUtc;
            row.UpdatedByUserId = updatedBy;
        }

        return await TrySaveAsync(key, isFirstWrite: version == 0, cancellationToken).ConfigureAwait(false);
    }



    /// <inheritdoc />
    /// <exception cref="DbUpdateException">The delete failed for a reason other than a lost race.</exception>
    public async Task<bool> RemoveAsync
    (
        string key,
        long version,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(key);

        var row = await FindAsync(key, cancellationToken).ConfigureAwait(false);

        if (row is null)
        {
            // Nothing is stored, which is version 0: a reset of a setting at its default is done.
            return version == 0;
        }

        if (row.Version != version)
        {
            return false;
        }

        _context.Settings.Remove(row);

        return await TrySaveAsync(key, isFirstWrite: false, cancellationToken).ConfigureAwait(false);
    }



    private Task<Setting?> FindAsync(string key, CancellationToken cancellationToken)
    {
        return _context
            .Settings
            .SingleOrDefaultAsync(setting => setting.Key == key, cancellationToken);
    }



    /// <summary>
    /// Saves the change put into the context. A change that lost a race to someone else's is not
    /// stored.
    /// </summary>
    /// <param name="key">The key of the setting that changes.</param>
    /// <param name="isFirstWrite">
    /// <see langword="true"/> when the change adds the first value of <paramref name="key"/>: only
    /// then can a refused save be another first write that won the race.
    /// </param>
    /// <param name="cancellationToken">Stops the save.</param>
    /// <returns><see langword="false"/> when the change lost a race.</returns>
    /// <exception cref="DbUpdateException">The save failed for a reason other than a lost race.</exception>
    private async Task<bool> TrySaveAsync(string key, bool isFirstWrite, CancellationToken cancellationToken)
    {
        try
        {
            await _context
                .SaveAsync(cancellationToken)
                .ConfigureAwait(false);

            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            // Someone else changed or removed the row between this read and this write.
            return false;
        }
        catch (DbUpdateException) when (isFirstWrite)
        {
            // Two first writes race on the primary key and the second is refused (ADR 0011 §5).
            // Any other failure goes on. An update or a delete has a row that exists by
            // construction, so the question below would always say "lost a race": there any
            // failure that is not a concurrency one goes on as it is (Barefoot#907). The row that was
            // refused is still tracked until the finally below; the question that follows is a query
            // and does not save it.
            if (!await _context.Settings.AnyAsync(setting => setting.Key == key, cancellationToken).ConfigureAwait(false))
            {
                throw;
            }

            return false;
        }
        finally
        {
            _context.ChangeTracker.Clear();
        }
    }
}
