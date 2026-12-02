using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Digests;

public sealed class DigestErrorsTests
{
    [Fact]
    public void NotFound_when_formatted_names_the_digest()
    {
        Assert.Equal("digest.not_found", DigestErrors.NotFound.Name);
        Assert.Equal(404, DigestErrors.NotFound.Status);
        Assert.Equal("There is no digest 7.", DigestErrors.NotFound.Format(7));
    }
}
