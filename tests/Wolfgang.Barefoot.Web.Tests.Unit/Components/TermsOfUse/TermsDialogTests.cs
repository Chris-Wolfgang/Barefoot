using System.Net;
using System.Runtime.CompilerServices;
using Bunit;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Web.Components.TermsOfUse;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components.TermsOfUse;

/// <summary><see cref="TermsDialog"/> while the answer is being saved.</summary>
public sealed class TermsDialogTests : ShellContext
{
    private readonly TaskCompletionSource _saved = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private readonly StrongBox<int> _calls = new();

    private readonly StrongBox<CancellationToken> _token = new();



    [Fact]
    public async Task Continue_when_pressed_again_while_saving_says_so_and_saves_once()
    {
        var accepted = new StrongBox<int>();
        var dialog = Dialog(() => accepted.Value++);

        var first = PressAsync(dialog);
        Assert.StartsWith("Saving your answer…", dialog.Find("[role=status]").TextContent, StringComparison.Ordinal);
        await PressAsync(dialog);

        _saved.SetResult();
        await first;

        Assert.Equal((1, 1), (_calls.Value, accepted.Value));
        Assert.Empty(dialog.FindAll("[role=status]"));
    }



    [Fact]
    public async Task Continue_when_the_person_leaves_stops_the_call_and_reports_nothing()
    {
        var accepted = new StrongBox<int>();
        var dialog = Dialog(() => accepted.Value++);
        var press = PressAsync(dialog);

        await DisposeComponentsAsync();
        Assert.True(_token.Value.IsCancellationRequested);
        _saved.SetCanceled(_token.Value);
        await press;

        Assert.Equal(0, accepted.Value);
    }



    [Fact]
    public async Task Continue_when_the_sign_in_is_over_leaves_it_to_the_layout()
    {
        var failure = new ApiCallException(HttpStatusCode.Unauthorized, null);
        var dialog = Dialog(() => { });
        _saved.SetException(failure);

        Assert.Same(failure, await Assert.ThrowsAsync<ApiCallException>(() => PressAsync(dialog)));
    }



    private IRenderedComponent<TermsDialog> Dialog(Action accepted)
    {
        var dialog = Render<TermsDialog>
        (
            parameters => parameters
                .Add
                (
                    terms => terms.Accept,
                    async token =>
                    {
                        _calls.Value++;
                        _token.Value = token;

                        await _saved.Task.WaitAsync(token);
                    }
                )
                .Add(terms => terms.OnAccepted, accepted)
        );
        dialog
            .Find("fluent-checkbox")
            .Change(true);

        return dialog;
    }



    private static Task PressAsync(IRenderedComponent<TermsDialog> dialog)
    {
        return dialog
            .FindAll("fluent-button")
            .Single(button => string.Equals(button.TextContent.Trim(), "Continue", StringComparison.Ordinal))
            .ClickAsync();
    }
}
