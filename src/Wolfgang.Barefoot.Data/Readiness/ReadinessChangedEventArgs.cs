namespace Wolfgang.Barefoot.Data.Readiness;

/// <summary>The state <see cref="DatabaseReadiness"/> has moved to.</summary>
public sealed class ReadinessChangedEventArgs : EventArgs
{
    /// <summary>Makes the arguments of a move to <paramref name="state"/>.</summary>
    public ReadinessChangedEventArgs(ReadinessState state)
    {
        State = state;
    }



    /// <summary>The new state.</summary>
    public ReadinessState State { get; }
}
