using Microsoft.EntityFrameworkCore.Migrations.Operations;

namespace Wolfgang.Barefoot.Maintenance.Tests.Unit;

/// <summary>
/// The screen counts a type change on a sized column and fails closed on an operation it does not
/// know (#905).
/// </summary>
public sealed class DataLossScreenFailClosedTests
{
    private const string Migration = "20260201000000_AddRuns";



    public static TheoryData<MigrationOperation> HarmlessOperations => new()
    {
        new CreateTableOperation { Name = "run" },
        new AddColumnOperation { Table = "run", Name = "status", ClrType = typeof(int) },
        new RenameTableOperation { Name = "run", NewName = "search_run" },
        new RenameColumnOperation { Table = "run", Name = "status", NewName = "state" },
        new RenameIndexOperation { Table = "run", Name = "ix_a", NewName = "ix_b" },
        new CreateIndexOperation { Table = "run", Name = "ix_run_status", Columns = ["status"] },
        new DropIndexOperation { Table = "run", Name = "ix_run_status" },
        new AddPrimaryKeyOperation { Table = "run", Name = "pk_run", Columns = ["id"] },
        new DropPrimaryKeyOperation { Table = "run", Name = "pk_run" },
        new AddForeignKeyOperation { Table = "run", Name = "fk_run_app_user", Columns = ["owner_id"], PrincipalTable = "app_user" },
        new DropForeignKeyOperation { Table = "run", Name = "fk_run_app_user" },
        new AddUniqueConstraintOperation { Table = "run", Name = "ak_run", Columns = ["code"] },
        new DropUniqueConstraintOperation { Table = "run", Name = "ak_run" },
        new AddCheckConstraintOperation { Table = "run", Name = "ck_run", Sql = "status > 0" },
        new DropCheckConstraintOperation { Table = "run", Name = "ck_run" },
        new InsertDataOperation { Table = "run_status", Columns = ["id"], Values = new object[,] { { 1 } } },
        new EnsureSchemaOperation { Name = "audit" },
        new CreateSequenceOperation { Name = "run_seq", ClrType = typeof(long) },
        new RenameSequenceOperation { Name = "run_seq", NewName = "search_run_seq" },
    };



    public static TheoryData<MigrationOperation, string> UnknownOperations => new()
    {
        { new UpdateDataOperation { Table = "run_status", KeyColumns = ["id"], KeyValues = new object[,] { { 1 } }, Columns = ["name"], Values = new object[,] { { "x" } } }, nameof(UpdateDataOperation) },
        { new DropSequenceOperation { Name = "run_seq" }, nameof(DropSequenceOperation) },
        { new AlterTableOperation { Name = "run" }, nameof(AlterTableOperation) },
        { new AlterDatabaseOperation(), nameof(AlterDatabaseOperation) },
    };



    [Fact]
    public void Find_when_a_sized_column_goes_from_nvarchar_to_varchar_of_the_same_length_counts_it()
    {
        var steps = DataLossScreen.Find
        (
            Migration,
            [
                Alter
                (
                    column =>
                    {
                        column.ColumnType = "varchar(320)";
                        column.MaxLength = 320;
                        column.IsUnicode = false;
                    },
                    old =>
                    {
                        old.ColumnType = "nvarchar(320)";
                        old.MaxLength = 320;
                    }
                ),
            ]
        );

        Assert.Equal([new DataLossStep(Migration, "narrows column run.status")], steps);
    }



    [Fact]
    public void Find_when_a_decimal_column_becomes_money_counts_it()
    {
        var steps = DataLossScreen.Find
        (
            Migration,
            [
                Alter
                (
                    column => column.ColumnType = "money",
                    old =>
                    {
                        old.ColumnType = "decimal(18,2)";
                        old.Precision = 18;
                        old.Scale = 2;
                    }
                ),
            ]
        );

        Assert.Single(steps);
    }



    [Fact]
    public void Find_when_only_one_side_names_a_column_type_counts_it()
    {
        var steps = DataLossScreen.Find(Migration, [Alter(column => column.ColumnType = null, old => old.ColumnType = "nvarchar(40)")]);

        Assert.Single(steps);
    }



    [Fact]
    public void Find_when_the_same_type_grows_and_its_text_is_spaced_differently_does_not_count_it()
    {
        var steps = DataLossScreen.Find
        (
            Migration,
            [
                Alter
                (
                    column =>
                    {
                        column.ColumnType = "NVARCHAR(20)";
                        column.MaxLength = 20;
                    },
                    old =>
                    {
                        old.ColumnType = " nvarchar (10)";
                        old.MaxLength = 10;
                    }
                ),
            ]
        );

        Assert.Empty(steps);
    }



    [Theory]
    [InlineData(true, false, 1)]
    [InlineData(null, false, 1)]
    [InlineData(false, false, 0)]
    [InlineData(false, true, 0)]
    [InlineData(true, null, 0)]
    public void Find_when_a_column_changes_Unicode_counts_only_a_change_to_non_Unicode(bool? before, bool? after, int expected)
    {
        var steps = DataLossScreen.Find(Migration, [Alter(column => column.IsUnicode = after, old => old.IsUnicode = before)]);

        Assert.Equal(expected, steps.Count);
    }



    [Theory]
    [InlineData(true, false, "value", null, 1)]
    [InlineData(true, false, null, "getutcdate()", 1)]
    [InlineData(true, false, null, null, 0)]
    [InlineData(false, false, "value", null, 0)]
    [InlineData(true, true, "value", "getutcdate()", 0)]
    public void Find_when_a_nullable_column_is_made_required_counts_it_only_with_a_default
    (
        bool wasNullable,
        bool isNullable,
        string? defaultValue,
        string? defaultValueSql,
        int expected
    )
    {
        var steps = DataLossScreen.Find
        (
            Migration,
            [
                Alter
                (
                    column =>
                    {
                        column.IsNullable = isNullable;
                        column.DefaultValue = defaultValue;
                        column.DefaultValueSql = defaultValueSql;
                    },
                    old => old.IsNullable = wasNullable
                ),
            ]
        );

        Assert.Equal(expected, steps.Count);
    }



    [Theory]
    [MemberData(nameof(UnknownOperations))]
    public void Find_when_an_operation_is_not_known_to_be_harmless_counts_it_by_its_type(MigrationOperation operation, string typeName)
    {
        var steps = DataLossScreen.Find(Migration, [operation]);

        Assert.Equal([new DataLossStep(Migration, $"runs an operation the screen does not know: {typeName}")], steps);
    }



    [Theory]
    [MemberData(nameof(HarmlessOperations))]
    public void Find_when_an_operation_holds_and_removes_no_rows_finds_nothing(MigrationOperation operation)
    {
        Assert.Empty(DataLossScreen.Find(Migration, [operation]));
    }



    private static AlterColumnOperation Alter(Action<AlterColumnOperation> change, Action<ColumnOperation> before)
    {
        var column = new AlterColumnOperation
        {
            Table = "run",
            Name = "status",
            ClrType = typeof(string),
            OldColumn = new AddColumnOperation { ClrType = typeof(string) },
        };

        before(column.OldColumn);
        change(column);

        return column;
    }
}
