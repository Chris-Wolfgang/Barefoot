using Wolfgang.AuditTrail;
using Wolfgang.Barefoot.Data.Audit;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Audit;

public sealed class SystemAuditUserProviderTests
{
    [Fact]
    public void GetCurrentUser_when_asked_names_the_application_and_nobody_else()
    {
        var provider = new SystemAuditUserProvider("bf-maint");

        Assert.Equal(new AuditUser("bf-maint", OnBehalfOfUserId: null), provider.GetCurrentUser());
    }



    [Fact]
    public void Constructor_when_the_name_fills_the_column_accepts_it()
    {
        var name = new string('a', SystemAuditUserProvider.MaxNameLength);

        Assert.Equal(name, new SystemAuditUserProvider(name).GetCurrentUser().UserId);
    }



    [Fact]
    public void Constructor_when_the_name_is_one_character_too_long_throws()
    {
        var thrown = Assert.Throws<ArgumentException>
        (
            () => new SystemAuditUserProvider(new string('a', SystemAuditUserProvider.MaxNameLength + 1))
        );

        Assert.Equal("application", thrown.ParamName);
        Assert.StartsWith("An application's name has at most 256 characters.", thrown.Message, StringComparison.Ordinal);
    }



    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_when_the_name_is_empty_throws(string name)
    {
        var thrown = Assert.Throws<ArgumentException>(() => new SystemAuditUserProvider(name));

        Assert.Equal("application", thrown.ParamName);
    }



    [Fact]
    public void Constructor_when_given_no_name_throws()
    {
        var thrown = Assert.Throws<ArgumentNullException>(() => new SystemAuditUserProvider(null!));

        Assert.Equal("application", thrown.ParamName);
    }



    [Fact]
    public void MaxNameLength_when_read_is_the_width_of_the_user_id_column()
    {
        Assert.Equal(256, SystemAuditUserProvider.MaxNameLength);
    }
}
