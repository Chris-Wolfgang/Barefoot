using Microsoft.AspNetCore.Mvc;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Digests;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// The query string of a digest list: the members of <see cref="DigestFilter"/> and of
/// <see cref="PageRequest"/>, named in camelCase as the contract names everything (ADR 0012 §5).
/// Every member is optional.
/// </summary>
/// <param name="SearchId">Only digests of this search.</param>
/// <param name="From">Only digests stored on or after this UTC day.</param>
/// <param name="To">Only digests stored on or before this UTC day.</param>
/// <param name="Text">Only digests whose subject or plain-text body contains this text, whatever its case.</param>
/// <param name="UndeliveredOnly">Only digests that were not sent.</param>
/// <param name="After">The <c>nextCursor</c> of the page before the one wanted.</param>
/// <param name="Before">The <c>previousCursor</c> of the page after the one wanted.</param>
/// <param name="Sort"><c>created</c>, or <c>-created</c> (the default: newest first).</param>
/// <param name="Size">The number of rows wanted: 25 unless asked, at most 200.</param>
/// <param name="Status">Only digests that stand at this status: <c>Pending</c>, <c>Sent</c> or <c>Failed</c>.</param>
/// <param name="RunId">Only digests of this run.</param>
/// <param name="OwnerId">Only digests of this person's searches.</param>
/// <param name="Address">Only digests to this address, whatever its case.</param>
internal sealed record DigestListQuery
(
    [FromQuery(Name = "searchId")] Guid? SearchId = null,
    [FromQuery(Name = "from")] DateOnly? From = null,
    [FromQuery(Name = "to")] DateOnly? To = null,
    [FromQuery(Name = "text")] string? Text = null,
    [FromQuery(Name = "undeliveredOnly")] bool? UndeliveredOnly = null,
    [FromQuery(Name = "after")] string? After = null,
    [FromQuery(Name = "before")] string? Before = null,
    [FromQuery(Name = "sort")] string? Sort = null,
    [FromQuery(Name = "size")] int? Size = null,
    [FromQuery(Name = "status")] DeliveryStatus? Status = null,
    [FromQuery(Name = "runId")] Guid? RunId = null,
    [FromQuery(Name = "ownerId")] Guid? OwnerId = null,
    [FromQuery(Name = "address")] string? Address = null
)
{
    /// <summary>What the list is narrowed to.</summary>
    public DigestFilter Filter => new(SearchId, From, To, Text, UndeliveredOnly ?? false, Status, RunId, OwnerId, Address);



    /// <summary>Which page of the list.</summary>
    public PageRequest Page => new(After, Before, Sort, Size);
}
