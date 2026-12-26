using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Issues;

namespace Wolfgang.Barefoot.Data.Issues;

/// <summary>
/// The open issues in the database (ADR 0008 §7; DESIGN §8).
/// </summary>
public sealed class IssueStore : IIssueStore
{
    private readonly BarefootDbContext _context;



    /// <summary>
    /// Makes a store over a context.
    /// </summary>
    /// <param name="context">The database session to read and write through.</param>
    public IssueStore(BarefootDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }



    /// <inheritdoc />
    public async Task<bool> RaiseAsync(NewIssue issue, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(issue);

        var isOpen = await _context
            .OpenIssues
            .AsNoTracking()
            .AnyAsync
            (
                stored => stored.UserId == issue.UserId
                    && stored.Kind == issue.Kind
                    && stored.TargetId == issue.TargetId
                    && stored.ResolvedUtc == null,
                cancellationToken
            )
            .ConfigureAwait(false);

        if (isOpen)
        {
            return false;
        }

        // Two raises of the same issue at the same moment can both pass the check above, and the
        // person then has it twice. That is accepted: nothing is lost, both are put right together
        // (ResolveAsync takes every open one), and a unique index would need the resolved time in
        // its key.
        Add(issue);

        await _context
            .SaveAsync(cancellationToken)
            .ConfigureAwait(false);

        return true;
    }



    /// <inheritdoc />
    public async Task<int> ResolveAsync
    (
        IssueKind kind,
        Guid? targetId,
        DateTimeOffset resolvedUtc,
        CancellationToken cancellationToken
    )
    {
        var open = await _context
            .OpenIssues
            .Where(stored => stored.Kind == kind && stored.TargetId == targetId && stored.ResolvedUtc == null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var issue in open)
        {
            issue.ResolvedUtc = resolvedUtc;
        }

        await _context
            .SaveAsync(cancellationToken)
            .ConfigureAwait(false);

        return open.Count;
    }



    /// <inheritdoc />
    public async Task<int> ResolveEachAsync
    (
        IssueKind kind,
        IReadOnlyCollection<Guid> targetIds,
        DateTimeOffset resolvedUtc,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(targetIds);
        cancellationToken.ThrowIfCancellationRequested();

        if (targetIds.Count == 0)
        {
            return 0;
        }

        var ids = targetIds
            .Select(id => (Guid?)id)
            .Distinct()
            .ToList();

        var open = await _context
            .OpenIssues
            .Where(stored => stored.Kind == kind && stored.ResolvedUtc == null && ids.Contains(stored.TargetId))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var issue in open)
        {
            issue.ResolvedUtc = resolvedUtc;
        }

        await _context
            .SaveAsync(cancellationToken)
            .ConfigureAwait(false);

        return open.Count;
    }



    /// <inheritdoc />
    public async Task<IReadOnlyList<OpenIssueResponse>> ListOpenAsync
    (
        Guid userId,
        IReadOnlyCollection<IssueKind> kinds,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(kinds);

        var open = await Visible(userId, kinds)
            .AsNoTracking()
            .OrderByDescending(stored => stored.RaisedUtc)
            .ThenByDescending(stored => stored.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return open
            .Select(ResponseOf)
            .ToList();
    }



    /// <inheritdoc />
    public async Task<OpenIssueResponse?> AcknowledgeAsync
    (
        Guid userId,
        Guid issueId,
        IReadOnlyCollection<IssueKind> kinds,
        DateTimeOffset acknowledgedUtc,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(kinds);

        var issue = await Visible(userId, kinds)
            .SingleOrDefaultAsync(stored => stored.Id == issueId, cancellationToken)
            .ConfigureAwait(false);

        if (issue is null)
        {
            return null;
        }

        if (issue.AcknowledgedUtc is null)
        {
            issue.AcknowledgedUtc = acknowledgedUtc;

            await _context
                .SaveAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        return ResponseOf(issue);
    }



    /// <inheritdoc />
    public async Task<int> AcknowledgeAllAsync
    (
        Guid userId,
        IReadOnlyCollection<IssueKind> kinds,
        DateTimeOffset acknowledgedUtc,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(kinds);

        var unacknowledged = await Visible(userId, kinds)
            .Where(stored => stored.AcknowledgedUtc == null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var issue in unacknowledged)
        {
            issue.AcknowledgedUtc = acknowledgedUtc;
        }

        await _context
            .SaveAsync(cancellationToken)
            .ConfigureAwait(false);

        return unacknowledged.Count;
    }



    /// <inheritdoc />
    public async Task<int> RaiseForAdminsAsync(NewIssue issue, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(issue);

        var admins = await _context
            .AppUsers
            .AsNoTracking()
            .Where(user => user.Role == UserRole.Admin && user.Oid != AppUser.UnassignedOid)
            .Where
            (
                user => !_context.OpenIssues.Any
                (
                    stored => stored.UserId == user.Oid
                        && stored.Kind == issue.Kind
                        && stored.TargetId == issue.TargetId
                        && stored.ResolvedUtc == null
                )
            )
            .Select(user => user.Oid)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var admin in admins)
        {
            Add(issue with { UserId = admin });
        }

        await _context
            .SaveAsync(cancellationToken)
            .ConfigureAwait(false);

        return admins.Count;
    }



    /// <inheritdoc />
    public async Task<int> ResolveByHandAsync
    (
        IssueKind kind,
        Guid? targetId,
        Guid resolvedByUserId,
        string? note,
        DateTimeOffset resolvedUtc,
        CancellationToken cancellationToken
    )
    {
        var open = await _context
            .OpenIssues
            .Where(stored => stored.Kind == kind && stored.TargetId == targetId && stored.ResolvedUtc == null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var issue in open)
        {
            issue.ResolvedUtc = resolvedUtc;
            issue.ResolvedByUserId = resolvedByUserId;
            issue.ResolutionNote = note;
        }

        await _context
            .SaveAsync(cancellationToken)
            .ConfigureAwait(false);

        return open.Count;
    }



    private IQueryable<OpenIssue> Visible(Guid userId, IReadOnlyCollection<IssueKind> kinds)
    {
        return _context
            .OpenIssues
            .Where(stored => stored.UserId == userId && stored.ResolvedUtc == null && kinds.Contains(stored.Kind));
    }



    private static OpenIssueResponse ResponseOf(OpenIssue issue)
    {
        return new OpenIssueResponse
        (
            issue.Id,
            issue.Kind,
            issue.Subject,
            issue.ResolvesWhen,
            issue.TargetId,
            issue.RaisedUtc,
            issue.AcknowledgedUtc
        );
    }



    private void Add(NewIssue issue)
    {
        _context.OpenIssues.Add
        (
            new OpenIssue
            {
                Id = Guid.NewGuid(),
                UserId = issue.UserId,
                Kind = issue.Kind,
                Subject = issue.Subject,
                ResolvesWhen = issue.ResolvesWhen,
                TargetId = issue.TargetId,
                RaisedUtc = issue.RaisedUtc,
            }
        );
    }
}
