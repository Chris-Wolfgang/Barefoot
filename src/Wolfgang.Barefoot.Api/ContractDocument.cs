using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Wolfgang.Barefoot.Contracts;

namespace Wolfgang.Barefoot.Api;

/// <summary>
/// The OpenAPI document of the contract (ADR 0010 §2). The API serves it, a copy is committed at
/// <c>docs/api/openapi-v0.json</c>, and a test fails when the two differ.
/// </summary>
internal static class ContractDocument
{
    /// <summary>The member of the document that holds the contract revision (ADR 0010 §8).</summary>
    internal const string RevisionMember = "x-contract-revision";



    /// <summary>The address the document is served at.</summary>
    internal const string Route = "/openapi/" + ContractVersion.Name + ".json";



    /// <summary>
    /// Sets what the document says about itself, so that it is the same wherever the API runs.
    /// </summary>
    /// <param name="options">The options of the document.</param>
    public static void Configure(OpenApiOptions options)
    {
        options.AddDocumentTransformer
        (
            (document, _, _) =>
            {
                Describe(document);

                return Task.CompletedTask;
            }
        );
    }



    /// <summary>
    /// Writes the title, the contract version and the contract revision, and removes the address of
    /// the server that happened to generate the document.
    /// </summary>
    /// <param name="document">The document.</param>
    internal static void Describe(OpenApiDocument document)
    {
        document.Info = new OpenApiInfo
        {
            Title = "Barefoot API",
            Version = ContractVersion.Name,
        };

        document.Servers = [];

        document.Extensions = new Dictionary<string, IOpenApiExtension>(StringComparer.Ordinal)
        {
            [RevisionMember] = new JsonNodeExtension(ContractVersion.Revision),
        };
    }
}
