namespace Wolfgang.Barefoot.Web.Presentation;

/// <summary>
/// A resort in the editor's resort picker.
/// </summary>
/// <param name="Id">The resort.</param>
/// <param name="Name">Its name.</param>
/// <param name="Note">Its code and the drive from its gateway, or since when the site no longer lists it.</param>
/// <param name="IsChosen">Whether the search includes it.</param>
internal sealed record ResortPickItem(Guid Id, string Name, string Note, bool IsChosen);
