using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Core.Entities;

namespace Wolfgang.Barefoot.Data.Runs;

/// <summary>
/// Turns the room cards of one lookup into rows: a result per card, the room category of each
/// (new, or seen again), and the vocabulary values the cards name (DESIGN §7 and §8). Nothing is
/// saved here; the caller saves everything at once.
/// </summary>
internal sealed class RoomResultWriter
{
    private readonly BarefootDbContext _context;



    public RoomResultWriter(BarefootDbContext context)
    {
        _context = context;
    }



    /// <summary>
    /// Adds the rows of the cards to the context.
    /// </summary>
    /// <param name="request">The room lookup the cards belong to.</param>
    /// <param name="cards">The room cards the site showed.</param>
    /// <param name="capturedUtc">When they were captured.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    public async Task WriteAsync
    (
        SearchRequest request,
        IReadOnlyList<ScrapedRoom> cards,
        DateTimeOffset capturedUtc,
        CancellationToken cancellationToken
    )
    {
        var terms = cards
            .SelectMany(TermsOf)
            .Distinct()
            .ToList();
        var texts = terms
            .Select(term => term.Value)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        var codes = cards
            .Select(card => card.CategoryCode.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var knownValues = await _context
            .VocabularyValues
            .Where(value => texts.Contains(value.Value))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var knownCategories = await _context
            .RoomCategories
            .Where(category => category.ResortId == request.ResortId && codes.Contains(category.Code))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var vocabulary = See(terms, knownValues, capturedUtc);
        var categories = knownCategories.ToDictionary(category => category.Code, StringComparer.Ordinal);

        foreach (var card in cards)
        {
            Add(request, card, See(card, request.ResortId, categories, capturedUtc), vocabulary);
        }
    }



    /// <summary>
    /// The vocabulary values a card names: its level, view and type, and its features. A value is
    /// taken without the spaces around it; an empty one is left out.
    /// </summary>
    private static IEnumerable<(VocabularyKind Kind, string Value)> TermsOf(ScrapedRoom card)
    {
        (VocabularyKind Kind, string? Value)[] named =
        [
            (VocabularyKind.RoomLevel, card.Level),
            (VocabularyKind.RoomView, card.View),
            (VocabularyKind.RoomType, card.Type),
            .. card.Features.Select(feature => (VocabularyKind.RoomFeature, (string?)feature)),
        ];

        return named
            .Select(term => (term.Kind, Value: term.Value?.Trim() ?? string.Empty))
            .Where(term => term.Value.Length > 0);
    }



    /// <summary>
    /// Every value the cards name, by vocabulary and text: a known one is marked as seen again, a
    /// new one is added.
    /// </summary>
    private Dictionary<(VocabularyKind Kind, string Value), Guid> See
    (
        List<(VocabularyKind Kind, string Value)> terms,
        List<VocabularyValue> known,
        DateTimeOffset seenUtc
    )
    {
        var byTerm = known.ToDictionary(value => (value.Kind, value.Value));
        var ids = new Dictionary<(VocabularyKind Kind, string Value), Guid>();

        foreach (var term in terms)
        {
            if (byTerm.TryGetValue(term, out var value))
            {
                value.LastSeenUtc = seenUtc;
            }
            else
            {
                value = new VocabularyValue
                {
                    Id = Guid.NewGuid(),
                    Kind = term.Kind,
                    Value = term.Value,
                    FirstSeenUtc = seenUtc,
                    LastSeenUtc = seenUtc,
                };
                _context.VocabularyValues.Add(value);
            }

            ids[term] = value.Id;
        }

        return ids;
    }



    /// <summary>
    /// The room category of a card: a known one takes the name the site shows now and is marked as
    /// seen again, a new one is added.
    /// </summary>
    private Guid See
    (
        ScrapedRoom card,
        Guid resortId,
        Dictionary<string, RoomCategory> categories,
        DateTimeOffset seenUtc
    )
    {
        var code = card.CategoryCode.Trim();

        if (categories.TryGetValue(code, out var category))
        {
            category.Name = card.Name.Trim();
            category.LastSeenUtc = seenUtc;
        }
        else
        {
            category = new RoomCategory
            {
                Id = Guid.NewGuid(),
                ResortId = resortId,
                Code = code,
                Name = card.Name.Trim(),
                FirstSeenUtc = seenUtc,
                LastSeenUtc = seenUtc,
            };
            categories[code] = category;
            _context.RoomCategories.Add(category);
        }

        return category.Id;
    }



    private void Add
    (
        SearchRequest request,
        ScrapedRoom card,
        Guid categoryId,
        Dictionary<(VocabularyKind Kind, string Value), Guid> vocabulary
    )
    {
        var resultId = Guid.NewGuid();

        _context.RoomResults.Add
        (
            new RoomResult
            {
                Id = resultId,
                SearchRequestId = request.Id,
                RoomCategoryId = categoryId,
                RoomLevelId = IdOf(vocabulary, VocabularyKind.RoomLevel, card.Level),
                RoomViewId = IdOf(vocabulary, VocabularyKind.RoomView, card.View),
                RoomTypeId = IdOf(vocabulary, VocabularyKind.RoomType, card.Type),
                IsSoldOut = card.IsSoldOut,
                RemainingRoomCount = card.RemainingRoomCount,
                TotalAmount = card.TotalAmount,
            }
        );
        _context.RoomResultFeatures.AddRange
        (
            card
                .Features
                .Select(feature => IdOf(vocabulary, VocabularyKind.RoomFeature, feature))
                .OfType<Guid>()
                .Distinct()
                .Select(valueId => new RoomResultFeature { Id = Guid.NewGuid(), RoomResultId = resultId, VocabularyValueId = valueId })
        );
    }



    private static Guid? IdOf
    (
        Dictionary<(VocabularyKind Kind, string Value), Guid> vocabulary,
        VocabularyKind kind,
        string? text
    )
    {
        return vocabulary.TryGetValue((kind, text?.Trim() ?? string.Empty), out var id) ? id : null;
    }
}
