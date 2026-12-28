using Wolfgang.Barefoot.Contracts.Issues;

namespace Wolfgang.Barefoot.Core.Issues;

/// <summary>
/// Which kinds of Open issue a person may see (ADR 0008 §7; DESIGN §12): every person sees the kinds
/// about their own searches and digests, and an Admin also sees the Admin-only ones.
/// </summary>
public static class IssueKinds
{
    /// <summary>The kinds only an Admin sees.</summary>
    public static readonly IReadOnlyCollection<IssueKind> AdminOnly =
    [
        IssueKind.AllDeliveriesFailed,
        IssueKind.AirportWithoutTimeZone,
        IssueKind.NegativeFareStored,
        IssueKind.PriceOverCap,
    ];



    /// <summary>The kinds any person sees.</summary>
    public static readonly IReadOnlyCollection<IssueKind> Everyone =
    [
        IssueKind.DeliveryFailed,
        IssueKind.WindowPassed,
        IssueKind.ResortOffline,
        IssueKind.OwnerWithoutAddress,
    ];



    /// <summary>The kinds an Admin sees: every kind.</summary>
    public static readonly IReadOnlyCollection<IssueKind> Admin = [.. Everyone, .. AdminOnly];



    /// <summary>
    /// The kinds an Admin may mark resolved by hand (Barefoot#1028): those that nothing resolves on
    /// its own. Every other kind clears itself when what it is about is put right, and stays until then.
    /// </summary>
    public static readonly IReadOnlyCollection<IssueKind> ResolvableByHand =
    [
        IssueKind.NegativeFareStored,
        IssueKind.PriceOverCap,
    ];



    /// <summary>
    /// The kinds a person sees.
    /// </summary>
    /// <param name="isAdmin">Whether the person is an Admin.</param>
    public static IReadOnlyCollection<IssueKind> VisibleTo(bool isAdmin)
    {
        return isAdmin ? Admin : Everyone;
    }
}
