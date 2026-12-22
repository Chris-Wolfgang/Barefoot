namespace Wolfgang.Barefoot.Obe.Tests.Unit.Browser;

/// <summary>
/// The tests that drive Chromium. They share one <see cref="LocalPages"/> browser and run one class
/// at a time, so that no more than one Chromium of this project is busy at once and a test's time
/// limits are not spent waiting for another browser.
/// </summary>
[CollectionDefinition(Name)]
public sealed class ChromiumCollection : ICollectionFixture<LocalPages>
{
    /// <summary>The name of the collection.</summary>
    public const string Name = "Chromium";
}
