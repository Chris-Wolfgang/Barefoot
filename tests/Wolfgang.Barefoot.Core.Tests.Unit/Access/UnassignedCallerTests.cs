using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Entities;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Access;

/// <summary>
/// Before Entra, local runs act as the seeded "Unassigned" user, as an Admin (ADR 0004 §8;
/// Barefoot#129).
/// </summary>
public sealed class UnassignedCallerTests
{
    [Fact]
    public void PersonId_when_read_is_the_seeded_Unassigned_user()
    {
        Assert.Equal(AppUser.UnassignedOid, new UnassignedCaller().PersonId);
    }



    [Fact]
    public void Roles_when_read_is_Admin_alone()
    {
        Assert.Equal([AppRoles.Admin], new UnassignedCaller().Roles);
    }



    [Fact]
    public void Roles_when_read_cannot_be_changed_through_a_cast()
    {
        var roles = Assert.IsAssignableFrom<ICollection<string>>(new UnassignedCaller().Roles);

        Assert.True(roles.IsReadOnly);
    }



    [Fact]
    public void Visibility_when_taken_from_the_caller_sees_every_owner()
    {
        var caller = new UnassignedCaller();

        Assert.Equal
        (
            Visibility.EveryOwner,
            Visibility.Of(caller.PersonId, caller.Roles)
        );
    }
}
