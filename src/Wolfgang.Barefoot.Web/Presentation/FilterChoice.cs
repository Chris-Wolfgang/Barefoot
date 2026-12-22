using System.Globalization;
using Wolfgang.Barefoot.Contracts.Catalog;

namespace Wolfgang.Barefoot.Web.Presentation;

/// <summary>
/// A room value in one of the editor's digest filters (DESIGN §7, §12). A value the runs no longer find is
/// greyed and says for how long, and stays: it is never taken away, chosen or not.
/// </summary>
/// <param name="Id">The value.</param>
/// <param name="Text">The value as the booking site words it.</param>
/// <param name="StaleNote">"not seen in 6 runs" for a stale value, or <see langword="null"/>.</param>
/// <param name="IsChosen">Whether the filter shows rooms with it.</param>
internal sealed record FilterChoice(Guid Id, string Text, string? StaleNote, bool IsChosen)
{
    /// <summary>The values of one vocabulary, in the order the API listed them.</summary>
    /// <param name="vocabulary">Every value of every vocabulary.</param>
    /// <param name="kind">The vocabulary of the filter.</param>
    /// <param name="chosen">The values the filter holds.</param>
    public static IReadOnlyList<FilterChoice> Of(IEnumerable<VocabularyValueResponse> vocabulary, VocabularyKind kind, IReadOnlyCollection<Guid> chosen)
    {
        return vocabulary
            .Where(value => value.Kind == kind)
            .Select(value => new FilterChoice(value.Id, value.Value, StaleNoteOf(value), chosen.Contains(value.Id)))
            .ToList();
    }



    private static string? StaleNoteOf(VocabularyValueResponse value)
    {
        if (!value.IsStale)
        {
            return null;
        }

        return value.RunsSinceSeenCount == 1
            ? "not seen in 1 run"
            : string.Create(CultureInfo.InvariantCulture, $"not seen in {value.RunsSinceSeenCount} runs");
    }
}
