using Wolfgang.Barefoot.Core.Validation;

namespace Wolfgang.Barefoot.Core.Keys;

/// <summary>
/// A service refuses what it was asked, and says so with an <see cref="ErrorCode"/> (ADR 0012 §1). The
/// API answers with the code's status and a problem document; a caller in the same process catches it.
/// </summary>
// RCS1194 asks for the three standard constructors. None of them takes an error code, and an
// exception of this type without one would have nothing to answer with.
#pragma warning disable RCS1194
public sealed class ErrorCodeException : Exception
#pragma warning restore RCS1194
{
    /// <summary>
    /// Makes the exception of one error.
    /// </summary>
    /// <param name="code">The error.</param>
    /// <param name="arguments">One value per placeholder of the code's message, in order.</param>
    /// <exception cref="ArgumentException">The number of values differs from what the code takes.</exception>
    public ErrorCodeException(ErrorCode code, params object?[] arguments)
        : base(MessageOf(code, arguments))
    {
        Code = code;
    }



    private ErrorCodeException(ValidationFailure failure)
        : base(failure.Message)
    {
        Code = failure.Code;
    }



    /// <summary>The error.</summary>
    public ErrorCode Code { get; }



    /// <summary>
    /// The exception of a rule a value broke, with the message the failure already carries.
    /// </summary>
    /// <param name="failure">The broken rule, as a validator reported it.</param>
    /// <exception cref="ArgumentNullException"><paramref name="failure"/> is <see langword="null"/>.</exception>
    public static ErrorCodeException Of(ValidationFailure failure)
    {
        ArgumentNullException.ThrowIfNull(failure);

        return new ErrorCodeException(failure);
    }



    private static string MessageOf(ErrorCode code, object?[] arguments)
    {
        ArgumentNullException.ThrowIfNull(code);

        return code.Format(arguments);
    }
}
