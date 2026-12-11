using Wolfgang.Barefoot.Contracts.Digests;

namespace Wolfgang.Barefoot.Core.Digests;

/// <summary>
/// What a change to a recipient came to, and the recipient as stored when it was stored.
/// </summary>
/// <param name="Outcome">What became of the change.</param>
/// <param name="Recipient">The recipient as stored; <see langword="null"/> unless the outcome is <see cref="RecipientWriteOutcome.Done"/>.</param>
public sealed record RecipientWrite(RecipientWriteOutcome Outcome, RecipientResponse? Recipient = null);
