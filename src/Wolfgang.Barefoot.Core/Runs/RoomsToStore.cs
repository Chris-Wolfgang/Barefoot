using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Core.Entities;

namespace Wolfgang.Barefoot.Core.Runs;

/// <summary>
/// The result of one room lookup, written in one go (<see cref="IRunStore.StoreRoomsAsync"/>).
/// </summary>
public sealed record RoomsToStore
{
    /// <summary>The longest note a row keeps. A longer one is cut by whoever makes this record.</summary>
    public const int MaxNoteLength = 2000;



    /// <summary>The run.</summary>
    public required Guid RunId { get; init; }



    /// <summary>The room lookup.</summary>
    public required Guid RequestId { get; init; }



    /// <summary>
    /// The attempt the result is of. The store writes only while the row still says this attempt
    /// and has no result: the check and the write are then one step (ADR 0003).
    /// </summary>
    public required Guid Attempt { get; init; }



    /// <summary>Where the lookup stands from now on: succeeded, failed or not available.</summary>
    public required WorkStatus Status { get; init; }



    /// <summary>The hash of the reported result.</summary>
    public required string ResultSha256 { get; init; }



    /// <summary>When the result was captured.</summary>
    public required DateTimeOffset CapturedUtc { get; init; }



    /// <summary>
    /// What the worker said went wrong, or what the site said when it does not offer the stay;
    /// <see langword="null"/> for a lookup that succeeded.
    /// </summary>
    public string? Note { get; init; }



    /// <summary>The room cards the site showed; empty unless the lookup succeeded.</summary>
    public IReadOnlyList<ScrapedRoom> Rooms { get; init; } = [];



    /// <summary>
    /// The room cards the scraper skipped because their price was above $99,999.99; empty when none
    /// was. Each Admin gets an Open issue about them (Barefoot#916).
    /// </summary>
    public IReadOnlyList<SkippedPrice> SkippedPrices { get; init; } = [];
}
