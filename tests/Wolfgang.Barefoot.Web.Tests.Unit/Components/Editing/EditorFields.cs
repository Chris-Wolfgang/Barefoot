using System.Globalization;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.FluentUI.AspNetCore.Components;
using Wolfgang.Barefoot.Contracts.Searches;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components.Editing;

/// <summary>
/// Finds and fills the fields of the search editor by what a person reads on them.
/// </summary>
internal static class EditorFields
{
    /// <summary>The button with a text, or, for one named otherwise, with an accessible name.</summary>
    public static IElement Button(this IRenderedComponent<IComponent> page, string text)
    {
        return page
            .FindAll("fluent-button")
            .Single(button => string.Equals(button.GetAttribute("aria-label") ?? button.TextContent.Trim(), text, StringComparison.Ordinal));
    }



    /// <summary>The names of the buttons shown.</summary>
    public static IReadOnlyList<string> Buttons(this IRenderedComponent<IComponent> page)
    {
        return page
            .FindAll("fluent-button")
            .Select(button => button.GetAttribute("aria-label") ?? button.TextContent.Trim())
            .ToList();
    }



    /// <summary>The input with a label.</summary>
    public static T Field<T>(this IRenderedComponent<IComponent> page, string label)
        where T : IFluentField, IComponent
    {
        return page
            .FindComponents<T>()
            .Select(field => field.Instance)
            .Single(field => string.Equals(field.Label, label, StringComparison.Ordinal));
    }



    /// <summary>Whether there is an input with a label.</summary>
    public static bool HasField<T>(this IRenderedComponent<IComponent> page, string label)
        where T : IFluentField, IComponent
    {
        return page
            .FindComponents<T>()
            .Any(field => string.Equals(field.Instance.Label, label, StringComparison.Ordinal));
    }



    /// <summary>Enters a text.</summary>
    public static Task TypeAsync(this IRenderedComponent<IComponent> page, string label, string text)
    {
        return page.InvokeAsync(() => page.Field<FluentTextInput>(label).ValueChanged.InvokeAsync(text));
    }



    /// <summary>Enters a number.</summary>
    public static Task EnterAsync(this IRenderedComponent<IComponent> page, string label, int? number)
    {
        return page.InvokeAsync(() => page.Field<FluentTextInput>(label).ValueChanged.InvokeAsync(number?.ToString(CultureInfo.InvariantCulture)));
    }



    /// <summary>Picks from a list of numbers: a month or a day.</summary>
    public static Task PickAsync(this IRenderedComponent<IComponent> page, string label, int number)
    {
        return page.InvokeAsync(() => page.Field<FluentSelect<int?, int?>>(label).ValueChanged.InvokeAsync(number));
    }



    /// <summary>Ticks a resort, or clears it.</summary>
    public static Task TickAsync(this IRenderedComponent<IComponent> page, string label, bool isTicked)
    {
        return page.InvokeAsync(() => page.Field<FluentCheckbox>(label).ValueChanged.InvokeAsync(isTicked));
    }



    /// <summary>Turns flights on or off.</summary>
    public static Task SwitchFlightsAsync(this IRenderedComponent<IComponent> page, bool isOn)
    {
        return page.InvokeAsync(() => page.Field<FluentSwitch>("Include flights").ValueChanged.InvokeAsync(isOn));
    }



    /// <summary>Every input shown.</summary>
    public static IReadOnlyList<IFluentField> AllIn(IRenderedComponent<IComponent> page)
    {
        // A date picker holds a text input of its own, with the same label.
        IFluentField[] fields =
        [
            .. page.FindComponents<FluentTextInput>().Select(field => field.Instance),
            .. page.FindComponents<FluentSelect<int?, int?>>().Select(field => field.Instance),
            .. page.FindComponents<FluentSelect<Cabin?, Cabin?>>().Select(field => field.Instance),
            .. page.FindComponents<FluentDatePicker<DateOnly?>>().Select(field => field.Instance),
            .. page.FindComponents<FluentCheckbox>().Select(field => field.Instance),
            .. page.FindComponents<FluentSwitch>().Select(field => field.Instance),
        ];

        return fields
            .DistinctBy(field => field.Label, StringComparer.Ordinal)
            .ToList();
    }
}
