namespace Wolfgang.Barefoot.ApiClient;

/// <summary>
/// Binds a client method to the operation of the OpenAPI document it calls (ADR 0010 §4). It is the
/// only binding: a test fails when an operation has no method, or more than one, and when a method
/// names an operation the document does not have.
/// </summary>
/// <param name="id">The operation's <c>operationId</c>.</param>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class OperationAttribute(string id) : Attribute
{
    /// <summary>The operation's <c>operationId</c>.</summary>
    public string Id { get; } = id;
}
