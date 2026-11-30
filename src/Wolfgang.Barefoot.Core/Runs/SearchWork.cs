using System.Runtime.InteropServices;
using Wolfgang.Barefoot.Core.Entities;

namespace Wolfgang.Barefoot.Core.Runs;

/// <summary>
/// One piece of work one search wants in a run, and where that piece stands (<see cref="RunWork"/>).
/// </summary>
/// <param name="SearchId">The search.</param>
/// <param name="Status">Where the room lookup or the flight set stands.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct SearchWork(Guid SearchId, WorkStatus Status);
