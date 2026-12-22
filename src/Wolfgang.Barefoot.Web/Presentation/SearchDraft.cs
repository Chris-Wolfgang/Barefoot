using System.Text.Json;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Core.Validation;

namespace Wolfgang.Barefoot.Web.Presentation;

/// <summary>
/// A search while it is being edited (DESIGN §12): what the editor's fields hold, and the
/// <see cref="SearchDefinition"/> they make. It knows no UI framework, so its rules are tested without one.
/// </summary>
/// <remarks>
/// <para>
/// A choice that hides fields does not empty them: the dates of the other kind of window, the children of
/// a Sandals search, the resorts of the other brand and the flight values stay here while the person
/// changes their mind, and are left out of <see cref="ToDefinition"/> as long as they do not apply.
/// </para>
/// <para>
/// What the form has no field for (the run order, the recipients) is given back as it was read, so saving
/// a search never loses it. The longest flight and the most stops stay here while flights are off, as the
/// cabin does.
/// </para>
/// </remarks>
public sealed class SearchDraft
{
    /// <summary>What was read, for the values the form has no field for.</summary>
    private readonly SearchDefinition _read;

    private List<Guid> _resortIds;

    /// <summary>The resorts chosen before the person changed to the other brand.</summary>
    private List<Guid> _otherBrandResortIds = [];

    private readonly List<Guid> _airportIds;

    /// <summary>The room values each digest filter shows, by vocabulary.</summary>
    private readonly Dictionary<VocabularyKind, List<Guid>> _filterIds;

    /// <summary>What is stored, as text, to tell whether anything was changed.</summary>
    private string _stored;



    private SearchDraft(SearchDefinition definition)
    {
        _read = definition;
        _resortIds = [.. definition.ResortIds];
        _airportIds = [.. definition.DepartureAirportIds];
        _filterIds = new Dictionary<VocabularyKind, List<Guid>>
        {
            [VocabularyKind.RoomLevel] = [.. definition.RoomLevelIds],
            [VocabularyKind.RoomView] = [.. definition.RoomViewIds],
            [VocabularyKind.RoomType] = [.. definition.RoomTypeIds],
            [VocabularyKind.RoomFeature] = [.. definition.MustHaveFeatureIds],
        };

        Name = definition.Name;
        Brand = definition.Brand;
        WindowKind = definition.WindowKind;
        First = new MonthDayEntry(definition.RecurringFirstMonth, definition.RecurringFirstDay);
        Last = new MonthDayEntry(definition.RecurringLastMonth, definition.RecurringLastDay);
        FirstCheckIn = definition.FirstCheckIn;
        LastCheckIn = definition.LastCheckIn;
        NightCount = Entered(definition.NightCount);
        AdultCount = Entered(definition.AdultCount);
        ChildCount = definition.ChildCount;
        InfantCount = definition.InfantCount;
        IncludesFlights = definition.IncludeFlights;
        Cabin = definition.Cabin;
        MaxTotalAmount = definition.MaxTotalAmount;
        MaxDriveMinutes = definition.MaxDriveMinutes;
        MaxFlightMinutes = definition.MaxFlightMinutes;
        MaxStopCount = definition.MaxStopCount;

        _stored = TextOf(ToDefinition());
    }



    /// <summary>The search's name.</summary>
    public string? Name { get; set; }



    /// <summary>The brand; <see cref="ChooseBrand"/> changes it.</summary>
    public Brand Brand { get; private set; }



    /// <summary>The kind of check-in window.</summary>
    public WindowKind WindowKind { get; set; }



    /// <summary>The first day of a recurring window.</summary>
    public MonthDayEntry First { get; }



    /// <summary>The last day of a recurring window.</summary>
    public MonthDayEntry Last { get; }



    /// <summary>The first check-in date of a one-time window.</summary>
    public DateOnly? FirstCheckIn { get; set; }



    /// <summary>The last check-in date of a one-time window.</summary>
    public DateOnly? LastCheckIn { get; set; }



    /// <summary>The nights of the stay, or <see langword="null"/> while not entered.</summary>
    public int? NightCount { get; set; }



    /// <summary>The adults, or <see langword="null"/> while not entered.</summary>
    public int? AdultCount { get; set; }



    /// <summary>The children, used only when <see cref="TakesChildren"/>.</summary>
    public int? ChildCount { get; set; }



    /// <summary>The infants, used only when <see cref="TakesChildren"/>.</summary>
    public int? InfantCount { get; set; }



    /// <summary>Whether children and infants may travel: not at a Sandals resort.</summary>
    public bool TakesChildren => Brand != Brand.Sandals;



    /// <summary>The resorts chosen, in the order they were.</summary>
    public IReadOnlyList<Guid> ResortIds => _resortIds;



    /// <summary>Whether flights are looked up; <see cref="IncludeFlights"/> changes it.</summary>
    public bool IncludesFlights { get; private set; }



    /// <summary>The cabin, or <see langword="null"/> while not chosen.</summary>
    public Cabin? Cabin { get; set; }



    /// <summary>The departure airports chosen, in the order they were.</summary>
    public IReadOnlyList<Guid> DepartureAirportIds => _airportIds;



    /// <summary>Digest filter: the highest total price, or <see langword="null"/> for any.</summary>
    public decimal? MaxTotalAmount { get; set; }



    /// <summary>Digest filter: the longest drive to the resort in minutes, or <see langword="null"/> for any.</summary>
    public int? MaxDriveMinutes { get; set; }



    /// <summary>Digest filter, flights only: the longest flight each way in minutes, or <see langword="null"/> for any.</summary>
    public int? MaxFlightMinutes { get; set; }



    /// <summary>Digest filter, flights only: the most stops, or <see langword="null"/> for any.</summary>
    public int? MaxStopCount { get; set; }



    /// <summary>Whether the search differs from what is stored, or, for a new one, from what it started as.</summary>
    public bool HasChanges => !IsStill(_stored);



    /// <summary>
    /// A search nobody has entered anything for: the person's default party from their Profile, a Sandals
    /// search and a window that recurs every year.
    /// </summary>
    /// <param name="owner">The person the search is for.</param>
    internal static SearchDraft New(UserResponse owner)
    {
        return new SearchDraft
        (
            new SearchDefinition
            {
                Name = string.Empty,
                Brand = Brand.Sandals,
                NightCount = 0,
                AdultCount = owner.DefaultAdultCount,
                WindowKind = WindowKind.Recurring,
            }
        )
        {
            // Used once the person changes to Beaches.
            ChildCount = owner.DefaultChildCount,
            InfantCount = owner.DefaultInfantCount,
        };
    }



    /// <summary>The draft of a stored search.</summary>
    /// <param name="definition">The search's definition as it was read.</param>
    internal static SearchDraft Of(SearchDefinition definition)
    {
        return new SearchDraft(definition);
    }



    /// <summary>
    /// Changes the brand. The resorts chosen for the other brand are set aside, and are back when the
    /// person changes back; those of a search that had no brand yet stay.
    /// </summary>
    /// <param name="brand">The brand: Sandals or Beaches.</param>
    public void ChooseBrand(Brand brand)
    {
        if (Brand != Brand.NotSet && brand != Brand)
        {
            (_resortIds, _otherBrandResortIds) = (_otherBrandResortIds, _resortIds);
        }

        Brand = brand;
    }



    /// <summary>Chooses a resort, or takes it out.</summary>
    /// <param name="id">The resort.</param>
    /// <param name="isChosen">Whether it is searched.</param>
    public void ChooseResort(Guid id, bool isChosen)
    {
        Choose(_resortIds, id, isChosen);
    }



    /// <summary>Chooses a departure airport, or takes it out.</summary>
    /// <param name="id">The airport.</param>
    /// <param name="isChosen">Whether flights from it are looked up.</param>
    public void ChooseAirport(Guid id, bool isChosen)
    {
        Choose(_airportIds, id, isChosen);
    }



    /// <summary>The room values a digest filter shows, in the order they were chosen. Empty shows every value.</summary>
    /// <param name="kind">The vocabulary of the filter.</param>
    /// <exception cref="KeyNotFoundException"><paramref name="kind"/> is not a vocabulary.</exception>
    public IReadOnlyList<Guid> FilterOf(VocabularyKind kind)
    {
        return _filterIds[kind];
    }



    /// <summary>Chooses a room value for its digest filter, or takes it out.</summary>
    /// <param name="kind">The vocabulary of the value.</param>
    /// <param name="id">The value.</param>
    /// <param name="isChosen">Whether the digest shows rooms with it.</param>
    /// <exception cref="KeyNotFoundException"><paramref name="kind"/> is not a vocabulary.</exception>
    public void ChooseFilterValue(VocabularyKind kind, Guid id, bool isChosen)
    {
        Choose(_filterIds[kind], id, isChosen);
    }



    /// <summary>Turns flights on or off. A search that gets flights and has no cabin starts in economy.</summary>
    /// <param name="isIncluded">Whether flights are looked up.</param>
    public void IncludeFlights(bool isIncluded)
    {
        IncludesFlights = isIncluded;

        if (isIncluded)
        {
            Cabin ??= Contracts.Searches.Cabin.Economy;
        }
    }



    /// <summary>The definition the fields make, with only the values that apply.</summary>
    public SearchDefinition ToDefinition()
    {
        var recurs = WindowKind != WindowKind.OneTime;
        var isOnce = WindowKind != WindowKind.Recurring;

        return FlightFields.DropUnused
        (
            _read with
            {
                Name = Name ?? string.Empty,
                Brand = Brand,
                ResortIds = [.. _resortIds],
                NightCount = NightCount ?? 0,
                AdultCount = AdultCount ?? 0,
                ChildCount = TakesChildren ? ChildCount ?? 0 : 0,
                InfantCount = TakesChildren ? InfantCount ?? 0 : 0,
                WindowKind = WindowKind,
                RecurringFirstMonth = recurs ? First.Month : null,
                RecurringFirstDay = recurs ? First.Day : null,
                RecurringLastMonth = recurs ? Last.Month : null,
                RecurringLastDay = recurs ? Last.Day : null,
                FirstCheckIn = isOnce ? FirstCheckIn : null,
                LastCheckIn = isOnce ? LastCheckIn : null,
                IncludeFlights = IncludesFlights,
                Cabin = Cabin,
                DepartureAirportIds = [.. _airportIds],
                RoomLevelIds = [.. _filterIds[VocabularyKind.RoomLevel]],
                RoomViewIds = [.. _filterIds[VocabularyKind.RoomView]],
                RoomTypeIds = [.. _filterIds[VocabularyKind.RoomType]],
                MustHaveFeatureIds = [.. _filterIds[VocabularyKind.RoomFeature]],
                MaxTotalAmount = MaxTotalAmount,
                MaxDriveMinutes = MaxDriveMinutes,
                MaxFlightMinutes = MaxFlightMinutes,
                MaxStopCount = MaxStopCount,
            }
        );
    }



    /// <summary>What keeps it from being saved for a search in <paramref name="status"/>, by the rules the API uses.</summary>
    /// <param name="status">The status of the search; a new one is a Draft.</param>
    public IReadOnlyList<ValidationFailure> RefusalsFor(SearchStatus status)
    {
        return SearchCompleteness.RefusalsOf(ToDefinition(), status);
    }



    /// <summary>What is still left out that it needs to become Active.</summary>
    public IReadOnlyList<ValidationFailure> LeftOut()
    {
        return SearchCompleteness.LeftOutOf(ToDefinition());
    }



    /// <summary>
    /// The draft to go on with after a save: what the API stored, or, when the person typed on while it
    /// was saving, this draft with their newer changes.
    /// </summary>
    /// <param name="sent">The definition that was sent.</param>
    /// <param name="stored">The definition the API answered with.</param>
    public SearchDraft AfterSaving(SearchDefinition sent, SearchDefinition stored)
    {
        if (IsStill(TextOf(sent)))
        {
            return Of(stored);
        }

        _stored = TextOf(stored);

        return this;
    }



    private bool IsStill(string text)
    {
        return string.Equals(TextOf(ToDefinition()), text, StringComparison.Ordinal);
    }



    private static void Choose(List<Guid> chosen, Guid id, bool isChosen)
    {
        // Taken out first, so an id is never there twice.
        chosen.Remove(id);

        if (isChosen)
        {
            chosen.Add(id);
        }
    }



    /// <summary>A count as the form shows it: a Draft that left it out holds zero, and the field is empty.</summary>
    private static int? Entered(int count)
    {
        return count == 0
            ? null
            : count;
    }



    /// <summary>A definition as text: two records with lists are equal only when the lists are the same object.</summary>
    private static string TextOf(SearchDefinition definition)
    {
        return JsonSerializer.Serialize(definition, ContractsJson.Default.SearchDefinition);
    }
}
