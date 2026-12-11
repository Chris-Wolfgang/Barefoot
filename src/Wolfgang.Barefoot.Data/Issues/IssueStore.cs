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
