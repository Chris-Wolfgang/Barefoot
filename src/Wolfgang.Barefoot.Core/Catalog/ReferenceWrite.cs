namespace Wolfgang.Barefoot.Core.Catalog;

/// <summary>
/// What an Admin's change to a resort or an airport came to, and the row as stored when it was stored.
/// </summary>
/// <typeparam name="T">The row as the API answers it.</typeparam>
/// <param name="Outcome">What became of the change.</param>
/// <param name="Value">The row as stored; <see langword="null"/> unless the outcome is <see cref="ReferenceWriteOutcome.Done"/>.</param>
public sealed record ReferenceWrite<T>(ReferenceWriteOutcome Outcome, T? Value = null)
    where T : class;
