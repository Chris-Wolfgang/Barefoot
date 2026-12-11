namespace Wolfgang.Barefoot.Contracts.Digests;

/// <summary>
/// Narrows a digest list (ADR 0006 §5). Every member is optional; with none set the list is not narrowed.
/// </summary>
/// <param name="SearchId">Only digests of this search.</param>
/// <param name="From">Only digests stored on or after this date.</param>
/// <param name="To">Only digests stored on or before this date.</param>
/// <param name="Text">Only digests that contain this text.</param>
/// <param name="UndeliveredOnly">Only digests that were not sent.</param>
/// <param name="Status">Only digests that stand at this status.</param>
/// <param name="RunId">Only digests of this run.</param>
/// <param name="OwnerId">Only digests of this person's searches.</param>
/// <param name="Address">Only digests to this address, whatever its case.</param>
public sealed record DigestFilter
(
    Guid? SearchId = null,
    DateOnly? From = null,
    DateOnly? To = null,
    string? Text = null,
    bool UndeliveredOnly = false,
    DeliveryStatus? Status = null,
    Guid? RunId = null,
    Guid? OwnerId = null,
    string? Address = null
);
