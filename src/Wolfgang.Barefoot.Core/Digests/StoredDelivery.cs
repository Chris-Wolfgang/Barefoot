using Wolfgang.Barefoot.Contracts.Digests;

namespace Wolfgang.Barefoot.Core.Digests;

/// <summary>
/// One stored digest for one address, whole: where it stands, and the bodies that were or will be
/// mailed (ADR 0006 §1).
/// </summary>
/// <param name="Delivery">Where the delivery stands.</param>
/// <param name="HtmlBody">The HTML part.</param>
/// <param name="TextBody">The plain-text part.</param>
public sealed record StoredDelivery
(
    DigestDeliveryResponse Delivery,
    string HtmlBody,
    string TextBody
);
