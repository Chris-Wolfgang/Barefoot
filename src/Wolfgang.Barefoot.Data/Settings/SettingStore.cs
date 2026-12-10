using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Core.Settings;

namespace Wolfgang.Barefoot.Data.Settings;

/// <summary>
/// The stored settings, from the <c>setting</c> table (ADR 0011 §2 and §4). Every read is one
/// statement and tracks nothing.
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
}
