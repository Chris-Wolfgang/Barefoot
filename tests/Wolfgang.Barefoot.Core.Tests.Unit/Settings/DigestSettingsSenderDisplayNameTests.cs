using Wolfgang.Barefoot.Core.Settings;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Settings;

/// <summary>The name mail from Barefoot shows as its sender (ADR 0011 §11; Barefoot#111).</summary>
public sealed class DigestSettingsSenderDisplayNameTests
{
    [Fact]
    public void SenderDisplayName_when_read_is_the_product_name_and_takes_effect_at_once()
    {
        Assert.Equal("digest.sender_display_name", DigestSettings.SenderDisplayName.Name);
        Assert.Equal("Barefoot Vacation", DigestSettings.SenderDisplayName.Default);
        Assert.False(DigestSettings.SenderDisplayName.RequiresRestart);
        Assert.Equal("The name mail from Barefoot shows as its sender.", DigestSettings.SenderDisplayName.Description);
    }



    [Theory]
    [InlineData("Barefoot")]
    [InlineData("Lee's résumé of resorts")]
    public void SenderDisplayName_when_given_a_name_allows_it(string name)
    {
        Assert.Null(DigestSettings.SenderDisplayName.Validate(name));
    }



    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void SenderDisplayName_when_given_a_blank_name_refuses_it(string name)
    {
        Assert.Equal("The sender's name cannot be blank.", DigestSettings.SenderDisplayName.Validate(name));
    }
}
