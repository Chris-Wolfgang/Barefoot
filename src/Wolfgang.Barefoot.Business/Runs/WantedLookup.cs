using System.Runtime.InteropServices;
using Wolfgang.Barefoot.Core.Entities;

namespace Wolfgang.Barefoot.Business.Runs;

/// <summary>
/// One lookup one search wants in a run, and where that lookup stands (<see cref="RunOutcome"/>).
/// A lookup several searches share is named once for each of them.
/// </summary>
/// <param name="SearchId">The search that wants the lookup.</param>
/// <param name="Status">Where the lookup stands: a room lookup or a flight set.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct WantedLookup(Guid SearchId, WorkStatus Status);
