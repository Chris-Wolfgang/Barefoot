namespace Wolfgang.Barefoot.Obe.Rooms;

/// <summary>
/// The texts of one room card on the Room step (docs/API-NOTES.md, "Room cards").
/// </summary>
/// <param name="Name">The room's name, for example <c>Grande Rondoval Butler Suite with Private Pool Sanctuary</c>.</param>
/// <param name="LevelText">The value after <c>Category Level:</c>, for example <c>Butler Level</c>.</param>
/// <param name="CodeText">The value after <c>Category Code:</c>, for example <c>RP</c>.</param>
/// <param name="PriceText">
/// The price, as <c>Room All–Inclusive Price: $14,044</c> (with an en dash) or <c>$14,044</c>, or
/// <see langword="null"/> when the card shows none.
/// </param>
/// <param name="StatusText">
/// <c>SOLD OUT for your dates</c>, <c>4 ROOMS LEFT</c>, or <see langword="null"/> when the card
/// shows neither.
/// </param>
public sealed record RoomCardTexts(string Name, string LevelText, string CodeText, string? PriceText, string? StatusText);
