using System.Globalization;
using Wolfgang.Barefoot.Obe.Browser;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// A booking page with no browser behind it, for testing Obe's lookups: every gesture is recorded
/// in <see cref="Gestures"/>, every element is there unless it is named in <see cref="Missing"/>,
/// and every script answers what the test told it to with <see cref="Answer"/>.
/// </summary>
/// <remarks>
/// A missing element makes a gesture on it return <see langword="false"/>, a count of it 0 and a
/// wait for it throw <see cref="TimeoutException"/>. Pauses take no time; their total is
/// <see cref="Paused"/>.
/// </remarks>
public sealed class ScriptedBookingPage : IBookingPage
{
    private readonly Dictionary<string, Queue<string?>> _answers = new(StringComparer.Ordinal);



    /// <summary>
    /// Every gesture made, in order, such as <c>go /room/</c>, <c>click #a</c>, <c>force-click #a</c>,
    /// <c>hover #a</c>, <c>type #a=PHL</c>, <c>select #a=AB1</c>, <c>press Enter</c>,
    /// <c>click-at 10,20</c>, <c>wait #a</c>, <c>wait-script the resort list</c> and
    /// <c>wait-address **/a/**</c>.
    /// </summary>
    public IList<string> Gestures { get; } = [];



    /// <summary>
    /// The selectors, scripts and address patterns that are not on the page.
    /// </summary>
    public ISet<string> Missing { get; } = new HashSet<string>(StringComparer.Ordinal);



    /// <summary>
    /// The HTTP status every address answers with; 200 unless set.
    /// </summary>
    public int? Status { get; set; } = 200;



    /// <summary>
    /// What opening an address throws, or <see langword="null"/> (the default) for nothing.
    /// </summary>
    public Exception? GoToFailure { get; set; }



    /// <summary>
    /// Called after each gesture is recorded, with the page and the gesture, so that a test can
    /// change the page as the site would, or cancel the lookup at a given step.
    /// </summary>
    public Action<ScriptedBookingPage, string>? AfterGesture { get; set; }



    /// <summary>
    /// The total of every pause asked for.
    /// </summary>
    public TimeSpan Paused { get; private set; }



    /// <summary>
    /// Sets what a script answers: each answer once, in order, and the last one from then on.
    /// </summary>
    /// <param name="script">The script.</param>
    /// <param name="answers">The answers; at least one.</param>
    /// <exception cref="ArgumentException">No answer is given.</exception>
    public void Answer(string script, params string?[] answers)
    {
        ArgumentNullException.ThrowIfNull(answers);

        if (answers.Length == 0)
        {
            throw new ArgumentException("A script needs at least one answer.", nameof(answers));
        }

        _answers[script] = new Queue<string?>(answers);
    }



    /// <inheritdoc/>
    public Task<int?> GoToAsync(Uri address, TimeSpan limit, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(address);
        Record(cancellationToken, $"go {address.AbsolutePath}");

        return GoToFailure is { } failure ? Task.FromException<int?>(failure) : Task.FromResult(Status);
    }



    /// <inheritdoc/>
    public Task WaitForSelectorAsync(string what, string selector, TimeSpan limit, CancellationToken cancellationToken) =>
        WaitAsync($"wait {selector}", selector, what, limit, cancellationToken);



    /// <inheritdoc/>
    public Task WaitForScriptAsync(string what, string script, TimeSpan limit, CancellationToken cancellationToken) =>
        WaitAsync($"wait-script {what}", script, what, limit, cancellationToken);



    /// <inheritdoc/>
    public Task WaitForAddressAsync(string what, string pattern, TimeSpan limit, CancellationToken cancellationToken) =>
        WaitAsync($"wait-address {pattern}", pattern, what, limit, cancellationToken);



    /// <inheritdoc/>
    public Task<int> CountAsync(string selector, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(Missing.Contains(selector) ? 0 : 1);
    }



    /// <inheritdoc/>
    public Task SelectOptionAsync(string selector, string value, CancellationToken cancellationToken) =>
        WaitAsync($"select {selector}={value}", selector, selector, TimeSpan.Zero, cancellationToken);



    /// <inheritdoc/>
    public Task<bool> ClickAsync(string selector, bool force, CancellationToken cancellationToken) =>
        GestureAsync(force ? $"force-click {selector}" : $"click {selector}", selector, cancellationToken);



    /// <inheritdoc/>
    public Task<bool> HoverAsync(string selector, CancellationToken cancellationToken) =>
        GestureAsync($"hover {selector}", selector, cancellationToken);



    /// <inheritdoc/>
    public Task<bool> TypeAsync(string selector, string text, CancellationToken cancellationToken) =>
        GestureAsync($"type {selector}={text}", selector, cancellationToken);



    /// <inheritdoc/>
    public Task PressAsync(string key, CancellationToken cancellationToken)
    {
        Record(cancellationToken, $"press {key}");

        return Task.CompletedTask;
    }



    /// <inheritdoc/>
    public Task ClickAtAsync(int x, int y, CancellationToken cancellationToken)
    {
        Record(cancellationToken, string.Create(CultureInfo.InvariantCulture, $"click-at {x},{y}"));

        return Task.CompletedTask;
    }



    /// <inheritdoc/>
    public Task<string?> ReadAsync(string script, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!_answers.TryGetValue(script, out var answers))
        {
            return Task.FromResult<string?>(null);
        }

        return Task.FromResult(answers.Count > 1 ? answers.Dequeue() : answers.Peek());
    }



    /// <inheritdoc/>
    public Task PauseAsync(TimeSpan duration, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Paused += duration;

        return Task.CompletedTask;
    }



    private void Record(CancellationToken cancellationToken, string gesture)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Gestures.Add(gesture);
        AfterGesture?.Invoke(this, gesture);
    }



    private Task<bool> GestureAsync(string gesture, string selector, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (Missing.Contains(selector))
        {
            return Task.FromResult(false);
        }

        Record(cancellationToken, gesture);

        return Task.FromResult(true);
    }



    private Task WaitAsync(string gesture, string target, string what, TimeSpan limit, CancellationToken cancellationToken)
    {
        Record(cancellationToken, gesture);

        return Missing.Contains(target)
            ? Task.FromException(new TimeoutException(string.Create(CultureInfo.InvariantCulture, $"Waited {limit.TotalSeconds:0.#} s for {what}.")))
            : Task.CompletedTask;
    }
}
