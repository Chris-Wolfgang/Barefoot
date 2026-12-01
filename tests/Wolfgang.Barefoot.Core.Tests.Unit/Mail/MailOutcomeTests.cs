using Wolfgang.Barefoot.Core.Mail;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Mail;

public sealed class MailOutcomeTests
{
    [Fact]
    public void Sent_when_read_is_sent_and_has_no_error()
    {
        Assert.True(MailOutcome.Sent.IsSent);
        Assert.Null(MailOutcome.Sent.Error);
    }



    [Fact]
    public void Failed_when_given_an_error_is_not_sent_and_keeps_it()
    {
        var outcome = MailOutcome.Failed("The mailbox is full.");

        Assert.False(outcome.IsSent);
        Assert.Equal("The mailbox is full.", outcome.Error);
    }



    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Failed_when_the_error_is_blank_throws(string error)
    {
        Assert.Throws<ArgumentException>("error", () => MailOutcome.Failed(error));
    }



    [Fact]
    public void OutgoingMail_when_made_keeps_its_parts()
    {
        var mail = new OutgoingMail("lee@example.com", "Winter week", "<p>Hello</p>", "Hello");

        Assert.Equal("lee@example.com", mail.ToAddress);
        Assert.Equal("Winter week", mail.Subject);
        Assert.Equal("<p>Hello</p>", mail.HtmlBody);
        Assert.Equal("Hello", mail.TextBody);
    }
}
