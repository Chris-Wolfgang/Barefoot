using System.Runtime.InteropServices;

namespace Wolfgang.Barefoot.Core.Results;

/// <summary>
/// The run and the search that one search's part of a run belongs to.
/// </summary>
/// <param name="RunId">The run.</param>
/// <param name="SearchId">The search.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct SearchRunKey(Guid RunId, Guid SearchId);
