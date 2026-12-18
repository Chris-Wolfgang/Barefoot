using Wolfgang.Barefoot.Tests.Architecture.Rules;
using Wolfgang.Barefoot.Tests.Architecture.Scanning;

namespace Wolfgang.Barefoot.Tests.Architecture;

/// <summary>
/// Nothing in <c>src/</c> deletes a room-vocabulary value: one no result shows any more is only
/// told stale and greyed (DESIGN §7; Barefoot#93).
/// </summary>
public sealed class VocabularyDeletionTests
{
    [Fact]
    public async Task VocabularyDeletesIn_when_given_the_repository_reports_nothing()
    {
        var sources = await RepositoryFiles.SourcesUnderAsync(VocabularySourceRules.SourceDirectory);

        Assert.Contains
        (
            sources,
            source => source.Text.Contains("VocabularyValues", StringComparison.Ordinal)
        );
        Assert.Empty(VocabularySourceRules.VocabularyDeletesIn(sources));
    }



    [Fact]
    public void VocabularyDeletesIn_when_code_removes_or_bulk_deletes_vocabulary_values_reports_each_place()
    {
        var sources = new[]
        {
            new SourceFile
            (
                "src/Wolfgang.Barefoot.Data/Catalog/Pruner.cs",
                """
                internal sealed class Pruner
                {
                    public async Task PruneAsync(BarefootDbContext context, VocabularyValue value, DateTimeOffset before)
                    {
                        context.VocabularyValues.Remove(value);
                        context.Set<VocabularyValue>().RemoveRange(value);
                        context.VocabularyValues.Where(row => row.LastSeenUtc < before).ExecuteDelete();
                        await context
                            .VocabularyValues
                            .Where(row => row.LastSeenUtc < before)
                            .ExecuteDeleteAsync();
                    }
                }
                """
            ),
            new SourceFile
            (
                "src/Wolfgang.Barefoot.Data/Migrations/Prune.cs",
                """
                internal sealed class Prune
                {
                    protected override void Up(MigrationBuilder migrationBuilder)
                    {
                        migrationBuilder.DeleteData(table: "vocabulary_value", keyColumn: "id", keyValue: 1);
                    }
                }
                """
            ),
        };

        Assert.Equal
        (
            [
                "src/Wolfgang.Barefoot.Data/Catalog/Pruner.cs(5): Remove",
                "src/Wolfgang.Barefoot.Data/Catalog/Pruner.cs(6): RemoveRange",
                "src/Wolfgang.Barefoot.Data/Catalog/Pruner.cs(7): ExecuteDelete",
                "src/Wolfgang.Barefoot.Data/Catalog/Pruner.cs(8): ExecuteDeleteAsync",
                "src/Wolfgang.Barefoot.Data/Migrations/Prune.cs(5): DeleteData",
            ],
            VocabularySourceRules.VocabularyDeletesIn(sources)
        );
    }



    [Fact]
    public void VocabularyDeletesIn_when_SQL_deletes_from_the_vocabulary_table_reports_each_string()
    {
        var sources = new[]
        {
            new SourceFile
            (
                "src/Wolfgang.Barefoot.Maintenance/Prune.cs",
                """"
                internal static class Prune
                {
                    public const string Plain = "DELETE FROM vocabulary_value";
                    public const string Raw = """delete from dbo.Vocabulary_Value""";
                    public const string Lines =
                        """
                        DELETE v
                        FROM vocabulary_value v
                        """;
                    public static string Of(int id) => $"DELETE FROM vocabulary_value WHERE id = {id}";
                }
                """"
            ),
        };

        Assert.Equal
        (
            [
                "src/Wolfgang.Barefoot.Maintenance/Prune.cs(3): SQL that deletes from vocabulary_value",
                "src/Wolfgang.Barefoot.Maintenance/Prune.cs(4): SQL that deletes from vocabulary_value",
                "src/Wolfgang.Barefoot.Maintenance/Prune.cs(6): SQL that deletes from vocabulary_value",
                "src/Wolfgang.Barefoot.Maintenance/Prune.cs(10): SQL that deletes from vocabulary_value",
            ],
            VocabularySourceRules.VocabularyDeletesIn(sources)
        );
    }



    [Fact]
    public void VocabularyDeletesIn_when_code_deletes_other_rows_or_only_reads_vocabulary_values_reports_nothing()
    {
        var sources = new[]
        {
            new SourceFile
            (
                "src/Wolfgang.Barefoot.Data/Searches/Store.cs",
                """
                internal sealed class Store
                {
                    public void Change(BarefootDbContext context, SearchRoomFilter link, VocabularyValue value, List<Guid> ids)
                    {
                        context.SearchRoomFilters.Remove(link);
                        context.SearchRoomFilters.RemoveRange(context.SearchRoomFilters.Where(row => row.VocabularyValueId == value.Id));
                        context.VocabularyValues.Add(value);
                        ids.Remove(value.Id);
                        Remove(value);
                        migrationBuilder.DeleteData(table: "search_room_filter", keyColumn: "id", keyValue: 1);
                        migrationBuilder.DeleteData(table: Tables.Vocabulary, keyColumn: "id", keyValue: 1);
                        migrationBuilder.DropTable(name: "vocabulary_value");
                        var read = "SELECT * FROM vocabulary_value";
                        var other = "DELETE FROM search_room_filter";
                    }
                }
                """
            ),
            new SourceFile
            (
                "tests/Wolfgang.Barefoot.Data.Tests.Unit/Cleanup.cs",
                "internal sealed class Cleanup { void Run(BarefootDbContext context) => context.VocabularyValues.ExecuteDelete(); }"
            ),
        };

        Assert.Empty(VocabularySourceRules.VocabularyDeletesIn(sources));
    }
}
