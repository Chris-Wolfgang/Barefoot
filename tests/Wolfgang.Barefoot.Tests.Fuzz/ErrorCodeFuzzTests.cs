using CsCheck;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Tests.Fuzz;

/// <summary>
/// An error code checks its message template when it is constructed, so that a template which would
/// throw when a message is written is refused at start-up instead. These properties try templates
/// built from the pieces a template is made of, well formed and not.
/// </summary>
public sealed class ErrorCodeFuzzTests
{
    private static readonly Gen<string> Text = Gen.String[Gen.Char["abc xyz.,:-01239"], 0, 6];

    private static readonly Gen<string> Index = Gen
        .Int[0, 12]
        .Select(index => index.ToString(System.Globalization.CultureInfo.InvariantCulture));

    private static readonly Gen<string> Suffix = OneOf("", ",8", ",-8", ":N2", ":D", ",6:F1", ",", ":", ", 4", ",x", ",1000001");

    private static readonly Gen<string> Placeholder = Gen.Select(Index, Suffix, (index, suffix) => $"{{{index}{suffix}}}");

    private static readonly Gen<string> Piece = Gen.Frequency
    (
        (6, Text),
        (6, Placeholder),
        (2, OneOf("{{", "}}")),
        (1, OneOf("{", "}", "{}", "{ 0}", "{0 }", "{a}", "{-1}", "{100}"))
    );

    private static readonly Gen<string> Template = Piece
        .Array[1, 6]
        .Select(string.Concat);



    [Fact]
    public void Format_when_the_template_was_accepted_writes_a_message()
    {
        Template.Sample
        (
            template =>
            {
                if (TryCreate(template) is { } code)
                {
                    var arguments = Enumerable
                        .Range(0, code.ArgumentCount)
                        .Select(object? (index) => index)
                        .ToArray();

                    Assert.NotNull(code.Format(arguments));
                }
            },
            iter: FuzzRun.Iterations
        );
    }



    [Fact]
    public void ArgumentCount_when_the_template_was_accepted_is_one_more_than_the_highest_placeholder()
    {
        Index
            .Array[0, 5]
            .Sample
            (
                indexes =>
                {
                    var template = "x" + string.Concat(indexes.Select(index => $"{{{index}}}"));

                    if (TryCreate(template) is { } code)
                    {
                        var highest = indexes
                            .Select(index => int.Parse(index, System.Globalization.CultureInfo.InvariantCulture))
                            .DefaultIfEmpty(-1)
                            .Max();

                        Assert.Equal(highest + 1, code.ArgumentCount);
                    }
                },
                iter: FuzzRun.Iterations
            );
    }



    private static Gen<string> OneOf(params string[] values)
    {
        return Gen
            .Int[0, values.Length - 1]
            .Select(index => values[index]);
    }



    /// <summary>
    /// The error code of <paramref name="template"/>, or nothing when the template is refused the
    /// documented way.
    /// </summary>
    private static ErrorCode? TryCreate(string template)
    {
        try
        {
            return new ErrorCode("fuzz.sample", 400, template);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
