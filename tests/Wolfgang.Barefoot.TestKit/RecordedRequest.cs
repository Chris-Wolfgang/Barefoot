namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// A request <see cref="RecordingHttpHandler"/> was sent.
/// </summary>
/// <param name="Method">Its method.</param>
/// <param name="Uri">Its address, made absolute against the client's base address.</param>
/// <param name="Authorization">Its <c>Authorization</c> header, or <see langword="null"/> for none.</param>
/// <param name="IfMatch">Its <c>If-Match</c> header, or <see langword="null"/> for none.</param>
/// <param name="Body">Its body as text, or <see langword="null"/> for none.</param>
public sealed record RecordedRequest
(
    HttpMethod Method,
    Uri Uri,
    string? Authorization,
    string? IfMatch = null,
    string? Body = null
);
