using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Core.Users;
using Wolfgang.Barefoot.Data.Users;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Users;

/// <summary>
/// The user store lists the people who have signed in, one page at a time (ADR 0012 §5). On SQLite.
/// </summary>
public sealed class UserStoreListTests
{
    private static readonly Guid Pat = Id(1);

    private static readonly Guid Kim = Id(2);

    private static readonly Guid Lee = Id(3);

    private static readonly Guid FirstSam = Id(4);

    private static readonly Guid SecondSam = Id(5);

    private static readonly UserFilter Everyone = new();

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, TimeSpan.Zero);



    [Fact]
    public async Task ListAsync_when_asked_for_the_first_page_gives_the_people_in_name_order_without_the_Unassigned_user()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var page = await new UserStore(context).ListAsync(Everyone, Query(size: 3), CancellationToken.None);

        Assert.Equal([Kim, Lee, Pat], page.Items.Select(user => user.Oid));
        Assert.Equal(0, page.FirstItemIndex);
        Assert.Equal(5, page.TotalCount);
        Assert.NotNull(page.NextCursor);
        Assert.Null(page.PreviousCursor);
    }



    [Fact]
    public async Task ListAsync_when_followed_by_its_cursors_walks_the_list_and_breaks_a_tie_in_the_name_by_the_id()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new UserStore(context);

        var first = await store.ListAsync(Everyone, Query(size: 4), CancellationToken.None);
        var second = await store.ListAsync(Everyone, Query(size: 4, after: first.NextCursor), CancellationToken.None);
        var back = await store.ListAsync(Everyone, Query(size: 1, before: second.PreviousCursor), CancellationToken.None);

        Assert.Equal([Kim, Lee, Pat, FirstSam], first.Items.Select(user => user.Oid));
        Assert.Equal([SecondSam], second.Items.Select(user => user.Oid));
        Assert.Equal(4, second.FirstItemIndex);
        Assert.Equal(5, second.TotalCount);
        Assert.Equal([FirstSam], back.Items.Select(user => user.Oid));
    }



    [Fact]
    public async Task ListAsync_when_the_sort_is_descending_gives_the_names_from_Z_to_A()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var page = await new UserStore(context).ListAsync(Everyone, Query(size: 5, sort: "-name"), CancellationToken.None);

        Assert.Equal([SecondSam, FirstSam, Pat, Lee, Kim], page.Items.Select(user => user.Oid));
    }



    [Fact]
    public async Task ListAsync_when_a_person_is_listed_counts_their_active_searches_only()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var page = await new UserStore(context).ListAsync(Everyone, Query(size: 5), CancellationToken.None);

        var pat = Assert.Single(page.Items, user => user.Oid == Pat);
        Assert.Equal(2, pat.ActiveSearchCount);
        Assert.Equal("pat@example.com", pat.Email);
        Assert.Equal(UserRole.Editor, pat.Role);
        Assert.Equal(0, Assert.Single(page.Items, user => user.Oid == Kim).ActiveSearchCount);
    }



    [Theory]
    [InlineData("sam", new[] { 4, 5 })]
    [InlineData("  LEE@EXAMPLE ", new[] { 3 })]
    [InlineData("nobody", new int[0])]
    public async Task ListAsync_when_asked_to_find_text_gives_the_people_whose_name_or_address_holds_it_whatever_its_case
    (
        string find,
        int[] expected
    )
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var page = await new UserStore(context).ListAsync(new UserFilter(find), Query(size: 5), CancellationToken.None);

        Assert.Equal(expected.Select(Id), page.Items.Select(user => user.Oid));
        Assert.Equal(expected.Length, page.TotalCount);
    }



    [Fact]
    public async Task ListAsync_when_only_those_who_can_own_a_search_are_asked_for_gives_those_who_accepted_the_terms_in_force()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var page = await new UserStore(context).ListAsync(new UserFilter(CanOwnSearchOnly: true), Query(size: 5), CancellationToken.None);

        Assert.Equal([Lee], page.Items.Select(user => user.Oid));
    }



    [Fact]
    public async Task ListAsync_when_the_filter_or_the_query_is_missing_throws()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new UserStore(context);

        await Assert.ThrowsAsync<ArgumentNullException>("filter", () => store.ListAsync(null!, Query(size: 1), CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("query", () => store.ListAsync(Everyone, null!, CancellationToken.None));
    }



    private static PageQuery Query
    (
        int size,
        string? sort = null,
        string? after = null,
        string? before = null
    )
    {
        var request = new PageRequest(after, before, sort, size);

        Assert.True(PageQuery.TryResolve(request, UserLists.Fields, UserLists.ByName, out var query));

        return query;
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();

        // Stored out of order, so that the order comes from the query and not from the insert.
        seed.AppUsers.AddRange
        (
            User(SecondSam, "Sam Example", "sam.two@example.com"),
            User(Pat, "Pat Example", "pat@example.com", UserRole.Editor, Terms.CurrentVersion + 1),
            User(Kim, "Kim Example", "kim@example.com"),
            User(FirstSam, "Sam Example", "sam.one@example.com"),
            User(Lee, "Lee Example", "lee@example.com", UserRole.Viewer, Terms.CurrentVersion)
        );
        seed.SearchMatrices.AddRange
        (
            Search(10, Pat, "Spring", SearchStatus.Active),
            Search(11, Pat, "Summer", SearchStatus.Active),
            Search(12, Pat, "Autumn", SearchStatus.Inactive),
            Search(13, Kim, "Winter", SearchStatus.Draft)
        );
        await seed.SaveChangesAsync();

        return database;
    }



    private static AppUser User
    (
        Guid oid,
        string name,
        string email,
        UserRole role = UserRole.Viewer,
        int? termsAccepted = null
    )
    {
        return new AppUser
        {
            Oid = oid,
            DisplayName = name,
            Email = email,
            LastSeenUtc = Now,
            Role = role,
            DisclaimerVersionAccepted = termsAccepted,
        };
    }



    private static SearchMatrix Search
    (
        int id,
        Guid owner,
        string name,
        SearchStatus status
    )
    {
        return new SearchMatrix
        {
            Id = Id(id),
            OwnerId = owner,
            Name = name,
            NormalizedName = SearchMatrix.NormalizeName(name),
            Brand = Brand.Sandals,
            Status = status,
            NightCount = 7,
            AdultCount = 2,
            WindowKind = WindowKind.Recurring,
        };
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
