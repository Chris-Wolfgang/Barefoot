using Wolfgang.AuditTrail;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Data.Audit;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Audit;

public sealed class CallerAuditUserProviderTests
{
    private static readonly Guid Pat = Guid.Parse("7b8293a4-b5c6-4d7e-a8f9-0a1b2c3d4e5f");



    [Fact]
    public void GetCurrentUser_when_a_person_is_signed_in_names_the_application_and_the_person()
    {
        var provider = new CallerAuditUserProvider("bf-api", new Caller { PersonId = Pat });

        Assert.Equal(new AuditUser("bf-api", Pat.ToString()), provider.GetCurrentUser());
    }



    [Fact]
    public void GetCurrentUser_when_nobody_is_signed_in_names_the_application_alone()
    {
        var provider = new CallerAuditUserProvider("bf-api", new Caller());

        Assert.Equal(new AuditUser("bf-api", OnBehalfOfUserId: null), provider.GetCurrentUser());
    }



    [Fact]
    public void GetCurrentUser_when_the_caller_changes_between_saves_names_the_one_of_the_moment()
    {
        var caller = new Caller { PersonId = Pat };
        var provider = new CallerAuditUserProvider("bf-api", caller);
        var first = provider.GetCurrentUser();

        caller.PersonId = null;

        Assert.Equal(Pat.ToString(), first.OnBehalfOfUserId);
        Assert.Null(provider.GetCurrentUser().OnBehalfOfUserId);
    }



    [Fact]
    public void Constructor_when_the_name_is_at_or_over_the_column_width_accepts_or_refuses_it()
    {
        var widest = new string('a', SystemAuditUserProvider.MaxNameLength);

        var thrown = Assert.Throws<ArgumentException>(() => new CallerAuditUserProvider(widest + "a", new Caller()));

        Assert.Equal(widest, new CallerAuditUserProvider(widest, new Caller()).GetCurrentUser().UserId);
        Assert.Equal("application", thrown.ParamName);
        Assert.StartsWith("An application's name has at most 256 characters.", thrown.Message, StringComparison.Ordinal);
    }



    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Constructor_when_the_name_is_blank_throws(string application)
    {
        Assert.Throws<ArgumentException>("application", () => new CallerAuditUserProvider(application, new Caller()));
    }



    [Fact]
    public void Constructor_when_the_caller_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("caller", () => new CallerAuditUserProvider("bf-api", null!));
    }



    private sealed class Caller : ICaller
    {
        public Guid? PersonId { get; set; }
    }
}
