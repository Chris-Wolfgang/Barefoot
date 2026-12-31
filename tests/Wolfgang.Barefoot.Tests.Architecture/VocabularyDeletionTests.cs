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



    [Fact]
    public void VocabularyDeletesIn_when_a_variable_holds_the_vocabulary_set_reports_each_delete_through_it()
    {
        var sources = new[]
        {
            new SourceFile
            (
                "src/Wolfgang.Barefoot.Data/Catalog/Pruner.cs",
                """
                internal sealed class Pruner
                {
                    private readonly DbSet<VocabularyValue> _values;

                    public async Task PruneAsync(BarefootDbContext context, DbSet<VocabularyValue> rows, IQueryable<VocabularyValue> query, VocabularyValue value)
                    {
                        var values = context.VocabularyValues;
                        values.RemoveRange(value);
                        rows.Remove(value);
                        await query.Where(row => row.Id == value.Id).ExecuteDeleteAsync();
                        _values.Remove(value);
                    }
                }
                """
            ),
        };

        Assert.Equal
        (
            [
                "src/Wolfgang.Barefoot.Data/Catalog/Pruner.cs(8): RemoveRange",
                "src/Wolfgang.Barefoot.Data/Catalog/Pruner.cs(9): Remove",
                "src/Wolfgang.Barefoot.Data/Catalog/Pruner.cs(10): ExecuteDeleteAsync",
                "src/Wolfgang.Barefoot.Data/Catalog/Pruner.cs(11): Remove",
            ],
            VocabularySourceRules.VocabularyDeletesIn(sources)
        );
    }



    [Fact]
    public void VocabularyDeletesIn_when_the_context_removes_vocabulary_values_reports_each_place()
    {
        var sources = new[]
        {
            new SourceFile
            (
                "src/Wolfgang.Barefoot.Data/Catalog/Pruner.cs",
                """
                internal sealed class Pruner
                {
                    private readonly BarefootDbContext _context;

                    public void Prune(BarefootDbContext db, VocabularyValue value, List<VocabularyValue> stale, DateTimeOffset before)
                    {
                        _context.Remove(value);
                        this._context.RemoveRange(stale);
                        db.RemoveRange(db.VocabularyValues.Where(row => row.LastSeenUtc < before));
                        var made = new VocabularyValue();
                        _context.Remove(made);
                    }
                }
                """
            ),
        };

        Assert.Equal
        (
            [
                "src/Wolfgang.Barefoot.Data/Catalog/Pruner.cs(7): Remove",
                "src/Wolfgang.Barefoot.Data/Catalog/Pruner.cs(8): RemoveRange",
                "src/Wolfgang.Barefoot.Data/Catalog/Pruner.cs(9): RemoveRange",
                "src/Wolfgang.Barefoot.Data/Catalog/Pruner.cs(11): Remove",
            ],
            VocabularySourceRules.VocabularyDeletesIn(sources)
        );
    }



    [Fact]
    public void VocabularyDeletesIn_when_the_vocabulary_set_is_handed_to_a_method_that_deletes_through_it_reports_the_call()
    {
        var sources = new[]
        {
            new SourceFile
            (
                "src/Wolfgang.Barefoot.Data/Searches/Store.cs",
                """
                internal sealed class Store
                {
                    public void Save(BarefootDbContext context, List<VocabularyValue> held, List<SearchRecipient> recipients)
                    {
                        Sync(context.SearchRecipients, recipients);
                        Sync
                        (
                            context.VocabularyValues,
                            held
                        );
                        Links.Sync(held: held, rows: context.Set<VocabularyValue>());
                    }
                }
                """
            ),
            new SourceFile
            (
                "src/Wolfgang.Barefoot.Data/Searches/Links.cs",
                """
                internal static class Links
                {
                    public static void Sync<TLink>(DbSet<TLink> rows, List<TLink> held)
                        where TLink : class
                    {
                        rows.RemoveRange(held);
                    }
                }
                """
            ),
        };

        Assert.Equal
        (
            [
                "src/Wolfgang.Barefoot.Data/Searches/Store.cs(6): Sync (RemoveRange)",
                "src/Wolfgang.Barefoot.Data/Searches/Store.cs(11): Sync (RemoveRange)",
            ],
            VocabularySourceRules.VocabularyDeletesIn(sources)
        );
    }



    [Fact]
    public void VocabularyDeletesIn_when_the_set_is_reached_through_a_property_a_loop_an_assignment_or_a_local_function_reports_each_place()
    {
        var sources = new[]
        {
            new SourceFile
            (
                "src/Wolfgang.Barefoot.Data/Catalog/Sweeper.cs",
                """
                internal sealed class Sweeper
                {
                    private readonly BarefootDbContext _db;

                    private DbSet<VocabularyValue> Values => _db.VocabularyValues;

                    public void Sweep(Wolfgang.Barefoot.Data.BarefootDbContext store, VocabularyValue value, string note, List<DbSet<VocabularyValue>> sets)
                    {
                        Values.Remove(value);
                        this.Values.Remove(value);
                        Values.Where(row => row.Id == value.Id).ExecuteDelete();
                        DbSet<VocabularyValue>? chosen;
                        chosen = store.VocabularyValues;
                        (chosen).Remove(value);
                        chosen!.Remove(value);
                        store.Remove(value);
                        note.Remove(0);
                        new List<VocabularyValue>().Remove(value);
                        foreach (DbSet<VocabularyValue> set in sets)
                        {
                            set.Remove(value);
                        }

                        Prune(store.VocabularyValues, value);

                        static void Prune(DbSet<VocabularyValue> rows, VocabularyValue gone)
                        {
                            rows.Remove(gone);
                        }
                    }
                }
                """
            ),
        };

        Assert.Equal
        (
            [
                "src/Wolfgang.Barefoot.Data/Catalog/Sweeper.cs(9): Remove",
                "src/Wolfgang.Barefoot.Data/Catalog/Sweeper.cs(10): Remove",
                "src/Wolfgang.Barefoot.Data/Catalog/Sweeper.cs(11): ExecuteDelete",
                "src/Wolfgang.Barefoot.Data/Catalog/Sweeper.cs(14): Remove",
                "src/Wolfgang.Barefoot.Data/Catalog/Sweeper.cs(15): Remove",
                "src/Wolfgang.Barefoot.Data/Catalog/Sweeper.cs(16): Remove",
                "src/Wolfgang.Barefoot.Data/Catalog/Sweeper.cs(21): Remove",
                "src/Wolfgang.Barefoot.Data/Catalog/Sweeper.cs(24): Prune (Remove)",
                "src/Wolfgang.Barefoot.Data/Catalog/Sweeper.cs(28): Remove",
            ],
            VocabularySourceRules.VocabularyDeletesIn(sources)
        );
    }



    [Fact]
    public void VocabularyDeletesIn_when_a_variable_or_the_context_deletes_other_rows_reports_nothing()
    {
        var sources = new[]
        {
            new SourceFile
            (
                "src/Wolfgang.Barefoot.Data/Searches/Store.cs",
                """
                internal sealed class Store
                {
                    private readonly BarefootDbContext _context;

                    public void Change(SearchRoomFilter link, List<VocabularyValue> known, VocabularyValue value, List<SearchRecipient> recipients)
                    {
                        var values = _context.VocabularyValues;
                        values.Add(value);
                        var filters = _context.SearchRoomFilters;
                        filters.Remove(link);
                        known.Remove(value);
                        _context.Remove(link);
                        _context.RemoveRange(recipients);
                        Sync(_context.SearchRecipients, recipients);
                        Read(_context.VocabularyValues);
                    }

                    private static void Sync<TLink>(DbSet<TLink> rows, List<TLink> held)
                        where TLink : class
                    {
                        rows.RemoveRange(held);
                    }

                    private static void Read(IQueryable<VocabularyValue> rows)
                    {
                        rows.ToList();
                    }
                }
                """
            ),
        };

        Assert.Empty(VocabularySourceRules.VocabularyDeletesIn(sources));
    }
}
