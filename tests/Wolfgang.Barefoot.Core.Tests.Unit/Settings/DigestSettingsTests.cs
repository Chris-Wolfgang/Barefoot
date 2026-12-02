using Wolfgang.Barefoot.Core.Settings;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Settings;

public sealed class DigestSettingsTests
{
    [Fact]
    public void MaxRecipientsPerOwner_when_read_is_five_and_allows_zero_to_twenty()
    {
        Assert.Equal("digest.max_recipients_per_owner", DigestSettings.MaxRecipientsPerOwner.Name);
        Assert.Equal(5, DigestSettings.MaxRecipientsPerOwner.Default);
        Assert.False(DigestSettings.MaxRecipientsPerOwner.RequiresRestart);
        Assert.Equal("How many extra recipients one person's address book may hold.", DigestSettings.MaxRecipientsPerOwner.Description);
        Assert.Null(DigestSettings.MaxRecipientsPerOwner.Validate(0));
        Assert.Null(DigestSettings.MaxRecipientsPerOwner.Validate(20));
        Assert.Equal("An address book holds between 0 and 20 recipients.", DigestSettings.MaxRecipientsPerOwner.Validate(-1));
        Assert.Equal("An address book holds between 0 and 20 recipients.", DigestSettings.MaxRecipientsPerOwner.Validate(21));
    }
}
