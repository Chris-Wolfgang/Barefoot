using Microsoft.OpenApi;
using Wolfgang.Barefoot.Contracts;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

public sealed class ContractDocumentTests
{
    [Fact]
    public void Describe_when_called_names_the_contract_version_and_its_revision()
    {
        var document = new OpenApiDocument();

        ContractDocument.Describe(document);

        Assert.Equal("Barefoot API", document.Info.Title);
        Assert.Equal(ContractVersion.Name, document.Info.Version);
        Assert.NotNull(document.Extensions);
        Assert.Equal
        (
            ContractVersion.Revision,
            Assert.IsType<JsonNodeExtension>(document.Extensions[ContractDocument.RevisionMember]).Node.GetValue<int>()
        );
    }



    [Fact]
    public void Describe_when_the_document_names_a_server_removes_it()
    {
        var document = new OpenApiDocument { Servers = [new OpenApiServer { Url = "http://localhost:5000" }] };

        ContractDocument.Describe(document);

        Assert.NotNull(document.Servers);
        Assert.Empty(document.Servers);
    }
}
