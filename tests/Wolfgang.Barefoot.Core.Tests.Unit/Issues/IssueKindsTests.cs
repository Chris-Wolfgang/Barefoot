using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Core.Issues;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Issues;

public sealed class IssueKindsTests
{
    [Fact]
    public void Everyone_when_read_holds_the_kinds_about_a_persons_own_searches_and_digests()
    {
        Assert.Equal([IssueKind.DeliveryFailed, IssueKind.WindowPassed, IssueKind.ResortOffline, IssueKind.OwnerWithoutAddress], IssueKinds.Everyone);
    }



    [Fact]
    public void AdminOnly_when_read_holds_the_kinds_only_an_Admin_sees()
    {
        Assert.Equal([IssueKind.AllDeliveriesFailed, IssueKind.AirportWithoutTimeZone, IssueKind.NegativeFareStored, IssueKind.PriceOverCap], IssueKinds.AdminOnly);
    }



    [Fact]
    public void Admin_when_read_holds_every_kind_once()
    {
        Assert.Equal
        (
            Enum.GetValues<IssueKind>().Order(),
            IssueKinds.Admin.Order()
        );
    }



    [Theory]
    [InlineData(true, 8)]
    [InlineData(false, 4)]
    public void VisibleTo_when_asked_for_an_Admin_or_not_answers_every_kind_or_the_shared_ones(bool isAdmin, int count)
    {
        Assert.Same(isAdmin ? IssueKinds.Admin : IssueKinds.Everyone, IssueKinds.VisibleTo(isAdmin));
        Assert.Equal(count, IssueKinds.VisibleTo(isAdmin).Count);
    }
}
