using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.FluentUI.AspNetCore.Components;
using Wolfgang.Barefoot.Web.Components.Editing;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components.Editing;

/// <summary>A whole number a person enters, which may be nothing yet.</summary>
public sealed class CountFieldTests : ShellContext
{
    private readonly List<int?> _entered = [];



    [Theory]
    [InlineData("7", 7, null)]
    [InlineData("-1", -1, null)]
    [InlineData("", null, null)]
    [InlineData(null, null, null)]
    [InlineData("7.5", null, "Enter a whole number.")]
    [InlineData("99999999999", null, "Enter a whole number.")]
    public async Task Enter_when_a_text_is_typed_gives_the_number_or_says_it_is_none(string? text, int? expected, string? message)
    {
        var field = Show(error: null);

        await field.TypeAsync("Nights", text!);

        Assert.Equal(expected, Assert.Single(_entered));
        Assert.Equal(message, field.Field<FluentTextInput>("Nights").Message);
        Assert.Equal(message is null ? null : MessageState.Error, field.Field<FluentTextInput>("Nights").MessageState);
    }



    [Fact]
    public async Task Render_when_it_is_wrong_shows_why_and_first_that_it_is_no_number()
    {
        var field = Show("Too many.");
        Assert.Equal("Too many.", field.Field<FluentTextInput>("Nights").Message);
        Assert.Equal("5", field.Field<FluentTextInput>("Nights").Value);
        Assert.Equal("number", field.Find("fluent-text-input").GetAttribute("type"));

        await field.TypeAsync("Nights", "x");
        Assert.Equal("Enter a whole number.", field.Field<FluentTextInput>("Nights").Message);

        await field.TypeAsync("Nights", "8");
        Assert.Equal("Too many.", field.Field<FluentTextInput>("Nights").Message);
    }



    private IRenderedComponent<CountField> Show(string? error)
    {
        return Render<CountField>
        (
            parameters => parameters
                .Add(field => field.Label, "Nights")
                .Add(field => field.Value, 5)
                .Add(field => field.Error, error)
                .Add(field => field.ValueChanged, EventCallback.Factory.Create<int?>(this, _entered.Add))
        );
    }
}
