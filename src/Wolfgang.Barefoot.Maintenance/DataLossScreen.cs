using Microsoft.EntityFrameworkCore.Migrations.Operations;

namespace Wolfgang.Barefoot.Maintenance;

/// <summary>
/// Screens the operations of a migration's rollback for data loss (ADR 0001 §4, docs/MIGRATE.md).
/// These count: a dropped table, a dropped column, a narrowing column change, deleted seeded rows,
/// raw SQL, and any operation the screen does not know to be harmless. It reads no database, so it
/// says what a rollback would do, not whether the table holds rows.
/// </summary>
internal static class DataLossScreen
{
    /// <summary>
    /// Finds the steps among <paramref name="operations"/> that would lose data, in the order given.
    /// </summary>
    /// <param name="migrationId">The id of the migration whose rollback <paramref name="operations"/> are.</param>
    /// <param name="operations">The operations of the rollback.</param>
    /// <exception cref="ArgumentNullException"><paramref name="migrationId"/> or <paramref name="operations"/> is null.</exception>
    public static IReadOnlyList<DataLossStep> Find(string migrationId, IEnumerable<MigrationOperation> operations)
    {
        ArgumentNullException.ThrowIfNull(migrationId);
        ArgumentNullException.ThrowIfNull(operations);

        return
        [
            .. operations
                .Select(Describe)
                .OfType<string>()
                .Select(description => new DataLossStep(migrationId, description)),
        ];
    }



    private static string? Describe(MigrationOperation operation)
    {
        return operation switch
        {
            DropTableOperation table => $"drops table {table.Name}",
            DropColumnOperation column => $"drops column {column.Table}.{column.Name}",
            AlterColumnOperation column => Narrows(column) ? $"narrows column {column.Table}.{column.Name}" : null,
            DeleteDataOperation rows => $"deletes seeded rows from {rows.Table}",
            // The tool does not inspect raw SQL, so it treats it as data-losing.
            SqlOperation => "runs raw SQL",
            _ when IsHarmless(operation) => null,
            // An operation the screen does not know fails closed (I7).
            _ => $"runs an operation the screen does not know: {operation.GetType().Name}",
        };
    }



    /// <summary>
    /// Whether <paramref name="operation"/> is one that holds no rows itself and removes none: it
    /// creates, adds, renames, or drops an index, a key or a constraint.
    /// </summary>
    private static bool IsHarmless(MigrationOperation operation)
    {
        return operation is CreateTableOperation
            or AddColumnOperation
            or RenameTableOperation
            or RenameColumnOperation
            or RenameIndexOperation
            or CreateIndexOperation
            or DropIndexOperation
            or AddPrimaryKeyOperation
            or DropPrimaryKeyOperation
            or AddForeignKeyOperation
            or DropForeignKeyOperation
            or AddUniqueConstraintOperation
            or DropUniqueConstraintOperation
            or AddCheckConstraintOperation
            or DropCheckConstraintOperation
            or InsertDataOperation
            or EnsureSchemaOperation
            or CreateSequenceOperation
            or RenameSequenceOperation;
    }



    /// <summary>
    /// Whether the change can hold less than the column held before: a size that shrinks or becomes
    /// limited, another CLR type, another column type family, a change to non-Unicode text, or a
    /// nullable column made required with a default that replaces its nulls.
    /// </summary>
    private static bool Narrows(AlterColumnOperation column)
    {
        var old = column.OldColumn;

        return Shrinks(old.MaxLength, column.MaxLength)
            || Shrinks(old.Precision, column.Precision)
            || Shrinks(old.Scale, column.Scale)
            || old.ClrType != column.ClrType
            || !string.Equals(Family(old.ColumnType), Family(column.ColumnType), StringComparison.OrdinalIgnoreCase)
            || (column.IsUnicode == false && old.IsUnicode != false)
            || (old.IsNullable && !column.IsNullable && (column.DefaultValue is not null || column.DefaultValueSql is not null));
    }



    /// <summary>
    /// The name of a store type without its size, e.g. <c>nvarchar</c> for <c>nvarchar(320)</c>.
    /// </summary>
    private static string? Family(string? columnType)
    {
        if (columnType is null)
        {
            return null;
        }

        var open = columnType.IndexOf('(', StringComparison.Ordinal);

        // Stryker disable once Equality : open is 0 only for a store type that starts with '(', which no provider names.
        return (open < 0 ? columnType : columnType[..open]).Trim();
    }



    private static bool Shrinks(int? before, int? after)
    {
        return after.HasValue && (!before.HasValue || after.Value < before.Value);
    }
}
