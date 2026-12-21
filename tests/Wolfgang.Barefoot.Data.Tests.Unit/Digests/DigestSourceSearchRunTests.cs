using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data.Digests;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Digests;

/// <summary>
/// The digest source names the search's part of the run, which a digest's links carry to the
/// Results screen (Barefoot#95). On SQLite.
/// </summary>
public sealed class DigestSourceSearchRunTests
{
    private static readonly Guid Owner = Guid.Parse("95200000-0000-4000-8000-000000000001");

    private static readonly Guid SearchId = Guid.Parse("95200000-0000-4000-8000-000000000002");

    private static readonly Guid RunId = Guid.Parse("95200000-0000-4000-8000-000000000003");

    private static readonly Guid Part = Guid.Parse("95200000-0000-4000-8000-000000000004");

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, TimeSpan.Zero);



    [Fact]
    public async Task ReadSearchAsync_when_the_search_is_part_of_the_run_names_that_part()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using (var seed = database.NewContext())
        {
            seed.AppUsers.Add(new AppUser { Oid = Owner, DisplayName = "Pat Example", Email = "pat@example.com", LastSeenUtc = Now });
            seed.SearchMatrices.Add
            (
                new SearchMatrix
                {
                    Id = SearchId,
                    OwnerId = Owner,
                    Name = "Winter week",
                    NormalizedName = SearchMatrix.NormalizeName("Winter week"),
                    Brand = Brand.Sandals,
                    Status = SearchStatus.Active,
                    NightCount = 7,
                    AdultCount = 2,
                    WindowKind = WindowKind.Recurring,
                    CreatedUtc = Now,
                }
            );
            seed.Runs.Add(new Run { Id = RunId, Trigger = "schedule", Status = RunStatus.InProgress, StartedUtc = Now });
            seed.MatrixRuns.Add
            (
                new MatrixRun
                {
                    Id = Part,
                    RunId = RunId,
                    SearchMatrixId = SearchId,
                    FirstCheckIn = new DateOnly(2027, 1, 9),
                    LastCheckIn = new DateOnly(2027, 2, 9),
                    Stage = SearchRunStage.Downloaded,
                }
            );
            await seed.SaveChangesAsync();
        }

        await using var context = database.NewContext();

        var search = await new DigestSource(context).ReadSearchAsync(RunId, SearchId, CancellationToken.None);

        Assert.NotNull(search);
        Assert.Equal(Part, search.SearchRunId);
    }
}
