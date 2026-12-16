using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Keys;

/// <summary>
/// A setting key is refused without a default, and the refusal names the default (ADR 0011 §2).
/// </summary>
public sealed class SettingKeyDefaultTests
{
    [Fact]
    public void Constructor_when_the_default_is_missing_names_it()
    {
        Assert.Throws<ArgumentNullException>("defaultValue", () => new SettingKey<string>("digest.sender_display_name", null!, "The sender."));
    }
}
