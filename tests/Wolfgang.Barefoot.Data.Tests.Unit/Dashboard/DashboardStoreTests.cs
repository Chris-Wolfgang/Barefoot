using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Dashboard;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data.Dashboard;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Dashboard;

/// <summary>
/// The Dashboard store reads a person's own searches, the runs that took them and the digests sent
/// to them (DESIGN §12; Barefoot#112). On SQLite.
/// </summary>
public sealed class DashboardStoreTests
{
    private static readonly Guid Pat = Id(1);

    private static readonly Guid Kim = Id(2);

    private static readonly Guid Winter = Id(10);

    private static readonly Guid Spring = Id(11);

    private static readonly Guid Draft = Id(12);

    private static readonly Guid KimSearch = Id(13);

    private static readonly Guid Bay = Id(20);

    private static readonly Guid Gateway = Id(21);

    private static readonly Guid Older = Id(30);

    private static readonly Guid Skipping = Id(31);

    private static readonly Guid KimOnly = Id(32);

    private static readonly Guid OlderWinter = Id(40);

    private static readonly Guid OlderSpring = Id(41);

    private static readonly Guid SkippedWinter = Id(42);

    private static readonly Guid KimPart = Id(43);

    private static readonly DateTimeOffset Now = new(2026, 12, 10, 6, 0, 0, 123, TimeSpan.Zero);

    private static readonly DateOnly CheckIn = new(2027, 2, 6);



    [Fact]
    public async Task ReadStripAsync_when_the_person_has_searches_and_digests_counts_and_dates_only_theirs()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var strip = await new DashboardStore(context).ReadStripAsync(Pat, CancellationToken.None);

        Assert.Equal(new DashboardStrip(2, Now.AddDays(-2), Now.AddDays(-2).AddHours(2)), strip);
    }



    [Fact]
    public async Task ReadStripAsync_when_the_person_has_nothing_answers_zero_and_no_dates()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var strip = await new DashboardStore(context).ReadStripAsync(Id(99), CancellationToken.None);

        Assert.Equal(new DashboardStrip(0, LastSearchedUtc: null, LastDigestUtc: null), strip);
    }



    [Fact]
    public async Task ReadLatestDigestAsync_when_digests_were_sent_to_the_person_answers_the_latest_sent()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var latest = await new DashboardStore(context).ReadLatestDigestAsync(Pat, CancellationToken.None);

        Assert.Equal(new SentDigest(Id(82), OlderSpring, Now.AddDays(-2).AddHours(2)), latest);
    }



    [Fact]
    public async Task ReadLatestDigestAsync_when_none_was_sent_to_the_person_answers_nothing()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        Assert.Null(await new DashboardStore(context).ReadLatestDigestAsync(Id(99), CancellationToken.None));
    }



    [Fact]
    public async Task ReadRecentAsync_when_runs_took_the_persons_searches_lists_the_latest_run_first_then_by_name()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var recent = await new DashboardStore(context).ReadRecentAsync(Pat, runCount: 10, CancellationToken.None);

        Assert.Equal([SkippedWinter, OlderSpring, OlderWinter], recent.Select(facts => facts.SearchRunId));
        Assert.Equal([Skipping, Older, Older], recent.Select(facts => facts.RunId));
        Assert.Equal(["Winter week", "Spring week", "Winter week"], recent.Select(facts => facts.SearchName));
    }



    [Fact]
    public async Task ReadRecentAsync_when_lookups_ended_differently_counts_them_for_each_part()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var recent = await new DashboardStore(context).ReadRecentAsync(Pat, runCount: 10, CancellationToken.None);

        var winter = Assert.Single(recent, facts => facts.SearchRunId == OlderWinter);
        Assert.Equal
        (
            new SearchRunFacts
            {
                SearchId = Winter,
                SearchName = "Winter week",
                NightCount = 7,
                AdultCount = 2,
                ChildCount = 1,
                InfantCount = 1,
                IncludeFlights = true,
                RunId = Older,
                SearchRunId = OlderWinter,
                RunStartedUtc = Now.AddDays(-2),
                Outcome = RunStatus.Incomplete,
                AbortReason = "The worker stopped.",
                LookupCount = 3,
                DoneLookupCount = 2,
                FailedLookupCount = 1,
                LastCapturedUtc = Now.AddDays(-2).AddMinutes(25),
                DigestSentUtc = Now.AddDays(-2).AddHours(1),
            },
            winter
        );
    }



    [Fact]
    public async Task ReadRecentAsync_when_a_part_was_skipped_or_wanted_nothing_gives_its_reason_and_no_counts()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var recent = await new DashboardStore(context).ReadRecentAsync(Pat, runCount: 10, CancellationToken.None);

        var skipped = Assert.Single(recent, facts => facts.SearchRunId == SkippedWinter);
        Assert.Equal("window passed", skipped.SkipReason);
        Assert.Equal((0, 0, 0), (skipped.LookupCount, skipped.DoneLookupCount, skipped.FailedLookupCount));
        Assert.Null(skipped.LastCapturedUtc);
        Assert.Null(skipped.DigestSentUtc);
        var spring = Assert.Single(recent, facts => facts.SearchRunId == OlderSpring);
        Assert.Equal(Now.AddDays(-2).AddHours(2), spring.DigestSentUtc);
    }



    [Fact]
    public async Task ReadRecentAsync_when_two_runs_started_at_the_same_instant_lists_the_greater_id_first()
    {
        await using var database = await SeededAsync();

        await using (var seed = database.NewContext())
        {
            seed.Runs.Add(new Run { Id = Id(33), Trigger = "manual", Status = RunStatus.Complete, StartedUtc = Now.AddDays(-2) });
            seed.MatrixRuns.Add(With(Part(Id(44), Id(33), Spring), entity => { entity.Outcome = RunStatus.Complete; }));
            await seed.SaveChangesAsync();
        }

        await using var context = database.NewContext();
        var recent = await new DashboardStore(context).ReadRecentAsync(Pat, runCount: 10, CancellationToken.None);

        Assert.Equal([SkippedWinter, Id(44), OlderSpring, OlderWinter], recent.Select(facts => facts.SearchRunId));
    }



    [Fact]
    public async Task ReadRecentAsync_when_given_one_run_reads_only_the_latest()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var recent = await new DashboardStore(context).ReadRecentAsync(Pat, runCount: 1, CancellationToken.None);

        Assert.Equal([SkippedWinter], recent.Select(facts => facts.SearchRunId));
    }



    [Fact]
    public async Task ReadRecentAsync_when_given_a_negative_run_count_throws()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => new DashboardStore(context).ReadRecentAsync(Pat, runCount: -1, CancellationToken.None));
    }



    [Fact]
    public void Constructor_when_given_no_context_throws()
    {
        Assert.Throws<ArgumentNullException>(() => new DashboardStore(null!));
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.AppUsers.AddRange
        (
            new AppUser { Oid = Pat, DisplayName = "Pat Example", Email = "pat@example.com", LastSeenUtc = Now },
            new AppUser { Oid = Kim, DisplayName = "Kim Example", Email = "kim@example.com", LastSeenUtc = Now }
        );
        seed.SearchMatrices.AddRange
        (
            With(Search(Winter, Pat, "Winter week"), entity => { entity.ChildCount = 1; entity.InfantCount = 1; entity.IncludeFlights = true; }),
            Search(Spring, Pat, "Spring week"),
            With(Search(Draft, Pat, "Someday"), entity => { entity.Status = SearchStatus.Draft; }),
            Search(KimSearch, Kim, "Kim's week")
        );
        seed.Airports.Add
        (
            new Airport
            {
                Id = Gateway,
                Code = "GGG",
                Name = "Example International",
                City = "Example City",
                Country = "Exampleland",
                FirstSeenUtc = Now,
            }
        );
        seed.Resorts.Add
        (
            new Resort
            {
                Id = Bay,
                Code = "RES1",
                Name = "Example Bay",
                Brand = Brand.Sandals,
                Island = "Example Island",
                GatewayAirportId = Gateway,
                FirstSeenUtc = Now,
            }
        );
        seed.Runs.AddRange
        (
            new Run { Id = Older, Trigger = "schedule", Status = RunStatus.Incomplete, StartedUtc = Now.AddDays(-2), AbortReason = "The worker stopped." },
            new Run { Id = Skipping, Trigger = "schedule", Status = RunStatus.Complete, StartedUtc = Now.AddDays(-1) },
            new Run { Id = KimOnly, Trigger = "schedule", Status = RunStatus.InProgress, StartedUtc = Now }
        );
        seed.MatrixRuns.AddRange
        (
            With(Part(OlderWinter, Older, Winter), entity => { entity.Outcome = RunStatus.Incomplete; }),
            With(Part(OlderSpring, Older, Spring), entity => { entity.Outcome = RunStatus.Complete; }),
            With(Part(SkippedWinter, Skipping, Winter), entity => { entity.Outcome = RunStatus.Complete; entity.SkipReason = "window passed"; }),
            Part(KimPart, KimOnly, KimSearch)
        );
        seed.SearchRequests.AddRange
        (
            With(Request(Id(60), Older, 0, WorkStatus.Succeeded), entity => { entity.CapturedUtc = Now.AddDays(-2).AddMinutes(10); }),
            With(Request(Id(61), Older, 1, WorkStatus.Failed), entity => { entity.CapturedUtc = Now.AddDays(-2).AddMinutes(25); }),
            Request(Id(62), Older, 2, WorkStatus.Pending),
            With(Request(Id(63), KimOnly, 0, WorkStatus.Succeeded), entity => { entity.CapturedUtc = Now.AddMinutes(5); })
        );
        seed.SearchItems.AddRange
        (
            Item(Id(70), OlderWinter, Id(60)),
            Item(Id(71), OlderWinter, Id(61)),
            Item(Id(72), OlderWinter, Id(62)),
            Item(Id(73), OlderSpring, Id(60)),
            Item(Id(74), KimPart, Id(63))
        );
        seed.DigestDeliveries.AddRange
        (
            Delivery(Id(80), OlderWinter, Pat, DeliveryStatus.Sent, Now.AddDays(-2).AddHours(1)),
            Delivery(Id(85), OlderWinter, Pat, DeliveryStatus.Sent, Now.AddDays(-2).AddMinutes(30)),
            Delivery(Id(81), OlderSpring, Pat, DeliveryStatus.Failed, sentUtc: null),
            Delivery(Id(82), OlderSpring, Pat, DeliveryStatus.Sent, Now.AddDays(-2).AddHours(2)),
            Delivery(Id(83), KimPart, Kim, DeliveryStatus.Sent, Now.AddHours(1)),
            Delivery(Id(84), OlderWinter, recipient: null, DeliveryStatus.Sent, Now.AddHours(2))
        );
        await seed.SaveChangesAsync();

        return database;
    }



    private static SearchMatrix Search(Guid id, Guid ownerId, string name)
    {
        return new SearchMatrix
        {
            Id = id,
            OwnerId = ownerId,
            Name = name,
            NormalizedName = SearchMatrix.NormalizeName(name),
            Brand = Brand.Sandals,
            Status = SearchStatus.Active,
            NightCount = 7,
            AdultCount = 2,
            WindowKind = WindowKind.Recurring,
            CreatedUtc = Now,
        };
    }



    private static MatrixRun Part(Guid id, Guid runId, Guid searchId)
    {
        return new MatrixRun
        {
            Id = id,
            RunId = runId,
            SearchMatrixId = searchId,
            FirstCheckIn = CheckIn,
            LastCheckIn = CheckIn.AddDays(3),
            Stage = SearchRunStage.Downloaded,
        };
    }



    private static SearchRequest Request(Guid id, Guid runId, int dayOffset, WorkStatus status)
    {
        return new SearchRequest
        {
            Id = id,
            RunId = runId,
            ResortId = Bay,
            CheckIn = CheckIn.AddDays(dayOffset),
            CheckOut = CheckIn.AddDays(dayOffset + 7),
            AdultCount = 2,
            RunOrder = SearchDefinition.NormalRunOrder,
            Status = status,
        };
    }



    private static SearchItem Item(Guid id, Guid partId, Guid requestId)
    {
        return new SearchItem { Id = id, MatrixRunId = partId, SearchRequestId = requestId };
    }



    private static DigestDelivery Delivery
    (
        Guid id,
        Guid partId,
        Guid? recipient,
        DeliveryStatus status,
        DateTimeOffset? sentUtc
    )
    {
        return new DigestDelivery
        {
            Id = id,
            MatrixRunId = partId,
            RecipientUserId = recipient,
            RecipientAddress = "someone@example.com",
            Subject = "Your digest",
            HtmlBody = "<p>Digest</p>",
            TextBody = "Digest",
            Status = status,
            CreatedUtc = Now.AddDays(-2),
            SentUtc = sentUtc,
        };
    }



    private static T With<T>(T entity, Action<T> change)
    {
        change(entity);

        return entity;
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
