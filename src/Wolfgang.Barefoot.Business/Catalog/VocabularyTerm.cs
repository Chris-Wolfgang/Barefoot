using System.Runtime.InteropServices;
using Wolfgang.Barefoot.Contracts.Catalog;

namespace Wolfgang.Barefoot.Business.Catalog;

/// <summary>
/// One value of a room vocabulary as a result showed it (<see cref="VocabularyDiscovery"/>).
/// </summary>
/// <param name="Kind">Which vocabulary the value belongs to.</param>
/// <param name="Value">The value, without spaces around it.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct VocabularyTerm(VocabularyKind Kind, string Value);
