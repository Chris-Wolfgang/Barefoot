namespace Wolfgang.Barefoot.Business.Digests;

/// <summary>
/// What every digest of an installation has in common (<see cref="DigestAssembly"/>).
/// </summary>
/// <param name="ProductName">The product's name, shown in the header, the links and the footer.</param>
/// <param name="Tagline">The line under the product's name.</param>
/// <param name="MaxRoomsPerResort">The most room cards a resort's section shows.</param>
public sealed record DigestLayout(string ProductName, string Tagline, int MaxRoomsPerResort);
