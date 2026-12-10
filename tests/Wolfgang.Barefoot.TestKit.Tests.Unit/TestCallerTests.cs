using Wolfgang.Barefoot.Core.Access;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class TestCallerTests
{
    private static readonly Guid Pat = Guid.Parse("7b8293a4-b5c6-4d7e-a8f9-0a1b2c3d4e5f");



    [Fact]
    public void PersonId_when_nothing_was_set_is_nobody()
    {
        ICaller caller = new TestCaller();

        Assert.Null(caller.PersonId);
    }



    [Fact]
    public void PersonId_when_set_is_read_back_and_can_be_changed()
    {
        var caller = new TestCaller { PersonId = Pat };
        ICaller seen = caller;

        Assert.Equal(Pat, seen.PersonId);

        caller.PersonId = null;

        Assert.Null(seen.PersonId);
    }



    [Fact]
    public void Roles_when_nothing_was_set_is_empty()
    {
        ICaller caller = new TestCaller();

        Assert.Empty(caller.Roles);
    }



    [Fact]
    public void Roles_when_set_is_read_back_and_can_be_changed()
    {
        var caller = new TestCaller { Roles = [AppRoles.Editor] };
        ICaller seen = caller;

        Assert.Equal([AppRoles.Editor], seen.Roles);

        caller.Roles = [AppRoles.Admin];

        Assert.Equal([AppRoles.Admin], seen.Roles);
    }



    [Fact]
    public void Identity_when_nothing_was_set_gives_no_name_and_no_address()
    {
        ICallerIdentity identity = new TestCaller();

        Assert.Null(identity.DisplayName);
        Assert.Null(identity.Email);
    }



    [Fact]
    public void Identity_when_set_is_read_back_and_can_be_changed()
    {
        var caller = new TestCaller { DisplayName = "Pat Example", Email = "pat@example.com" };
        ICallerIdentity seen = caller;

        Assert.Equal("Pat Example", seen.DisplayName);
        Assert.Equal("pat@example.com", seen.Email);

        caller.DisplayName = null;
        caller.Email = null;

        Assert.Null(seen.DisplayName);
        Assert.Null(seen.Email);
    }
}
