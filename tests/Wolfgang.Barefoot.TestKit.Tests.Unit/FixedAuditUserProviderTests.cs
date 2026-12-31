using Wolfgang.AuditTrail;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class FixedAuditUserProviderTests
{
    [Fact]
    public void GetCurrentUser_when_asked_twice_names_the_user_it_was_given_both_times()
    {
        var user = new AuditUser("bf-web", "5f6a7b8c-9d0e-4f1a-8b2c-3d4e5f6a7b8c");
        IAuditUserProvider provider = new FixedAuditUserProvider(user);

        Assert.Equal(user, provider.GetCurrentUser());
        Assert.Equal(new AuditUser("bf-web", "5f6a7b8c-9d0e-4f1a-8b2c-3d4e5f6a7b8c"), provider.GetCurrentUser());
    }
}
