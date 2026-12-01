namespace Wolfgang.Barefoot.Core.Digests;

/// <summary>
/// A room-vocabulary value a found room carries: which value, and what the site calls it.
/// </summary>
/// <param name="Id">The vocabulary value.</param>
/// <param name="Name">Its text as the site gave it.</param>
public sealed record NamedValue(Guid Id, string Name);
