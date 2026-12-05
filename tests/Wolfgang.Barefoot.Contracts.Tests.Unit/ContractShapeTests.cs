using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace Wolfgang.Barefoot.Contracts.Tests.Unit;

/// <summary>
/// Everything that crosses the API is a <see langword="record"/> with <see langword="init"/>-only
/// members (<c>docs/CODING-CONVENTIONS.md</c>, "Records and classes"). The check reads every public
/// type of the <c>Contracts</c> assembly; the types below it are the shapes it must report and the
/// shapes it must let through (<see cref="Guid"/> stands in for a struct that is no record).
/// </summary>
public sealed class ContractShapeTests
{
    private const BindingFlags PublicMembers =
        BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private static readonly string Fixtures = typeof(ContractShapeTests).FullName + "+";



    [Fact]
    public void ProblemsOf_when_given_every_public_type_of_Contracts_reports_nothing()
    {
        var types = typeof(ContractVersion)
            .Assembly
            .GetExportedTypes();

        Assert.Contains(typeof(Page<>), types);
        Assert.Contains(typeof(ProblemResponse), types);
        Assert.Empty(types.SelectMany(ProblemsOf));
    }



    [Fact]
    public void ProblemsOf_when_a_type_is_no_record_or_has_a_member_that_can_be_set_reports_each()
    {
        var settable = new SettableClass { Name = "Winter week" };
        var half = new HalfSettableRecord("WINTER") { Name = "Winter week", Count = 2 };
        var open = new OpenRecordStruct(7) { Size = 8 };

        Assert.Equal("Winter week", settable.Name);
        Assert.Equal(("WINTER", "Winter week", 2), (half.Code, half.Name, half.Count));
        Assert.Equal(8, open.Size);
        Assert.Equal
        (
            [
                "System.Guid is not a record",
                Fixtures + "HalfSettableRecord.Count can be set after construction",
                Fixtures + "HalfSettableRecord.Name can be set after construction",
                Fixtures + "OpenRecordStruct.Size can be set after construction",
                Fixtures + "SettableClass is not a record",
                Fixtures + "SettableClass.Name can be set after construction",
            ],
            new[] { typeof(SettableClass), typeof(HalfSettableRecord), typeof(OpenRecordStruct), typeof(Guid) }
                .SelectMany(ProblemsOf)
                .Order(StringComparer.Ordinal)
        );
    }



    [Fact]
    public void ProblemsOf_when_a_type_is_a_record_with_init_only_members_or_no_message_reports_nothing()
    {
        var closed = new ClosedRecord("WINTER") { Note = "Winter week" };
        var size = new ClosedRecordStruct(7);

        Assert.Equal(("WINTER", "Winter week"), (closed.Code, closed.Note));
        Assert.Equal(new ClosedRecord(string.Empty), ClosedRecord.Empty);
        Assert.Equal(7, size.Size);
        Assert.Equal(1, (int)Kind.Other + (int)Kind.None + ClosedRecord.Limit + Names.Version.Length);
        Assert.Empty
        (
            new[] { typeof(ClosedRecord), typeof(ClosedRecordStruct), typeof(Kind), typeof(Names), typeof(ContractsJson) }
                .SelectMany(ProblemsOf)
        );
    }



    /// <summary>
    /// What is wrong with the shape of one public type of <c>Contracts</c>, one line per problem.
    /// An enum and a static class carry values, not a message, and the JSON serializer context is
    /// the generated metadata of the messages; none of the three is checked.
    /// </summary>
    private static IEnumerable<string> ProblemsOf(Type type)
    {
        if (type.IsEnum || (type.IsAbstract && type.IsSealed) || typeof(JsonSerializerContext).IsAssignableFrom(type))
        {
            return [];
        }

        var notARecord = IsRecord(type) ? [] : new[] { $"{type.FullName} is not a record" };

        var settableProperties = type
            .GetProperties(PublicMembers)
            .Where(property => property.SetMethod is { IsPublic: true } setter && !IsInitOnly(setter))
            .Select(property => $"{type.FullName}.{property.Name} can be set after construction");

        var settableFields = type
            .GetFields(PublicMembers)
            .Where(field => !field.IsInitOnly && !field.IsLiteral)
            .Select(field => $"{type.FullName}.{field.Name} can be set after construction");

        return [.. notARecord, .. settableProperties, .. settableFields];
    }



    /// <summary>
    /// Whether the compiler built the type from a <see langword="record"/>: a record class has a
    /// clone method, and a record struct the method that prints its members.
    /// </summary>
    private static bool IsRecord(Type type)
    {
        const BindingFlags anyInstance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly;

        return type.GetMethod("<Clone>$", anyInstance) is not null
            || (type.IsValueType && type.GetMethod("PrintMembers", anyInstance) is not null);
    }



    private static bool IsInitOnly(MethodInfo setter)
    {
        return setter
            .ReturnParameter
            .GetRequiredCustomModifiers()
            .Contains(typeof(IsExternalInit));
    }



    private sealed class SettableClass
    {
        public string Name { get; set; } = string.Empty;
    }



    private sealed record HalfSettableRecord(string Code)
    {
        public int Count;

        public string Name { get; set; } = string.Empty;
    }



    private record struct OpenRecordStruct(int Size);



    private sealed record ClosedRecord(string Code)
    {
        public const int Limit = 0;

        public static readonly ClosedRecord Empty = new(string.Empty);

        public string? Note { get; init; }
    }



    private readonly record struct ClosedRecordStruct(int Size);



    private enum Kind
    {
        None = 0,
        Other = 1,
    }



    private static class Names
    {
        public const string Version = "";
    }
}
