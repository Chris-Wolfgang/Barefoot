using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Web.Presentation;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Presentation;

/// <summary>
/// The run order is edited as five steps and stored as 1, 25, 50, 75 or 99 (DESIGN §4; Barefoot#72).
/// </summary>
public sealed class SearchDraftRunOrderTests
{
    private static readonly SearchDefinition Stored = new()
    {
        Name = "Spring",
        Brand = Brand.Sandals,
        NightCount = 7,
        AdultCount = 2,
        WindowKind = WindowKind.Recurring,
        RunOrder = 75,
    };



    [Fact]
    public void Priority_when_a_search_is_new_is_normal_and_stored_as_50()
    {
        var owner = new UserResponse
        (
            Guid.NewGuid(), "Pat Example", "pat@example.com", UserRole.Editor, 0, 10, DateTimeOffset.UnixEpoch, 1, DateTimeOffset.UnixEpoch,
            CanOwnSearch: true, TimeZoneId: null, 2, 0, 0, SessionsValidAfterUtc: null, 1
        );

        var draft = SearchDraft.New(owner);

        Assert.Equal(RunPriority.Normal, draft.Priority);
        Assert.Equal(50, draft.ToDefinition().RunOrder);
    }



    [Fact]
    public void Priority_when_read_is_the_step_of_the_stored_run_order()
    {
        var draft = SearchDraft.Of(Stored);

        Assert.Equal(RunPriority.AboveNormal, draft.Priority);
        Assert.False(draft.HasChanges);
    }



    [Theory]
    [InlineData(RunPriority.Low, 1)]
    [InlineData(RunPriority.BelowNormal, 25)]
    [InlineData(RunPriority.Normal, 50)]
    [InlineData(RunPriority.High, 99)]
    public void Priority_when_changed_is_stored_as_its_run_order(RunPriority priority, int runOrder)
    {
        var draft = SearchDraft.Of(Stored);

        draft.Priority = priority;

        Assert.Equal(runOrder, draft.ToDefinition().RunOrder);
        Assert.True(draft.HasChanges);
    }



    [Fact]
    public void Priority_when_the_stored_run_order_is_not_one_of_the_five_keeps_it_until_changed()
    {
        var draft = SearchDraft.Of(Stored with { RunOrder = 60 });

        Assert.Equal(RunPriority.Normal, draft.Priority);
        Assert.Equal(60, draft.ToDefinition().RunOrder);

        draft.Priority = RunPriority.High;
        draft.Priority = RunPriority.Normal;

        Assert.Equal(60, draft.ToDefinition().RunOrder);
        Assert.False(draft.HasChanges);
    }
}
