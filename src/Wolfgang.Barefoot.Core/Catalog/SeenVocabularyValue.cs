using Wolfgang.Barefoot.Contracts.Catalog;

namespace Wolfgang.Barefoot.Core.Catalog;

/// <summary>
/// One room-vocabulary value and when a result last carried it (DESIGN §7).
/// </summary>
/// <param name="Id">The value.</param>
/// <param name="Kind">Which vocabulary it belongs to.</param>
/// <param name="Value">Its text as the site gave it.</param>
/// <param name="LastSeenUtc">When a result last carried it.</param>
public sealed record SeenVocabularyValue
(
    Guid Id,
    VocabularyKind Kind,
    string Value,
    DateTimeOffset LastSeenUtc
);
