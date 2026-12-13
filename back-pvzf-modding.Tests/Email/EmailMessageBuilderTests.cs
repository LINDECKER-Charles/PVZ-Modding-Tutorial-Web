using BoilerplateJWT.Infrastructure.Services.External.Email;
using MimeKit;
using Xunit;

namespace BoilerplateJWT.Tests.Email
{
    /// <summary>
    /// <see cref="EmailMessageBuilder"/> : expéditeur imposé par la configuration, Reply-To
    /// facultatif, refus des adresses forgées (CR/LF, nom affiché, listes), assainissement
    /// du sujet, corps multipart/alternative texte + HTML.
    /// </summary>
    public class EmailMessageBuilderTests
    {
        private static EmailSettings Settings(string fromName = "PVZF-Modding", string fromAddress = "")
        {
            EmailSettings settings = new()
            {
                Host = "smtp.hostinger.com",
                Port = 465,
                UseSsl = true,
                Username = "contact@example.com",
                Password = "x",
                FromName = fromName,
                FromAddress = fromAddress
            };
            settings.ApplyDefaults("App");
            return settings;
        }

        private static OutgoingEmail Email(string to = "user@test.local", string? replyTo = null, string subject = "Sujet") =>
            new(to, subject, "Bonjour,<br/>Lien : <a href=\"https://app.test/fr/verify?token=a%2Bb\">Vérifier</a>", replyTo);

        [Fact]
        public void Build_FromIsConfiguredMailbox_WithDisplayName()
        {
            MimeMessage message = EmailMessageBuilder.Build(Settings(), Email());

            MailboxAddress from = Assert.Single(message.From.Mailboxes);
            Assert.Equal("contact@example.com", from.Address);
            Assert.Equal("PVZF-Modding", from.Name);
            Assert.Equal("user@test.local", Assert.Single(message.To.Mailboxes).Address);
            Assert.Empty(message.ReplyTo);
        }

        [Fact]
        public void Build_ExplicitFromAddress_OverridesUsername()
        {
            MimeMessage message = EmailMessageBuilder.Build(Settings(fromAddress: "alias@example.com"), Email());

            Assert.Equal("alias@example.com", Assert.Single(message.From.Mailboxes).Address);
        }

        [Fact]
        public void Build_ReplyTo_IsSet_AndNeverReplacesFrom()
        {
            MimeMessage message = EmailMessageBuilder.Build(Settings(), Email(replyTo: "visitor@test.local"));

            Assert.Equal("visitor@test.local", Assert.Single(message.ReplyTo.Mailboxes).Address);
            Assert.Equal("contact@example.com", Assert.Single(message.From.Mailboxes).Address);
        }

        [Theory]
        [InlineData("user@test.local\r\nBcc: victim@test.local")]
        [InlineData("user@test.local\nBcc: victim@test.local")]
        [InlineData("Evil <user@test.local>")]
        [InlineData("<user@test.local>")]
        [InlineData("Team: user@test.local;")]
        [InlineData("user@test.local, other@test.local")]
        [InlineData("user@test.local; other@test.local")]
        [InlineData("user@test.local other@test.local")]
        [InlineData("not-an-address")]
        [InlineData("user@")]
        [InlineData("")]
        public void Build_ForgedRecipient_IsRejected(string to)
        {
            Assert.Throws<ArgumentException>(() => EmailMessageBuilder.Build(Settings(), Email(to: to)));
        }

        [Theory]
        [InlineData("visitor@test.local\r\nBcc: victim@test.local")]
        [InlineData("Visitor <visitor@test.local>")]
        [InlineData("visitor@test.local, other@test.local")]
        public void Build_ForgedReplyTo_IsRejected(string replyTo)
        {
            Assert.Throws<ArgumentException>(() => EmailMessageBuilder.Build(Settings(), Email(replyTo: replyTo)));
        }

        [Fact]
        public void Build_SubjectWithLineBreaks_IsFlattened()
        {
            MimeMessage message = EmailMessageBuilder.Build(Settings(), Email(subject: "Hello\r\nBcc: victim@test.local\u2028x"));

            Assert.Equal("Hello Bcc: victim@test.local x", message.Subject);
            Assert.DoesNotContain(message.Headers, h => h.Field == "Bcc");
        }

        [Fact]
        public void Build_DisplayNameWithLineBreaks_IsFlattened()
        {
            MimeMessage message = EmailMessageBuilder.Build(Settings(fromName: "PVZF\r\nBcc: x@test.local"), Email());

            Assert.Equal("PVZF Bcc: x@test.local", Assert.Single(message.From.Mailboxes).Name);
            Assert.DoesNotContain(message.Headers, h => h.Field == "Bcc");
        }

        [Fact]
        public void Build_Body_IsMultipartAlternative_WithTextKeepingLinks()
        {
            MimeMessage message = EmailMessageBuilder.Build(Settings(), Email());

            Assert.IsType<MultipartAlternative>(message.Body);
            Assert.Contains("href=\"https://app.test/fr/verify?token=a%2Bb\"", message.HtmlBody);
            Assert.Contains("Vérifier: https://app.test/fr/verify?token=a%2Bb", message.TextBody);
            Assert.DoesNotContain("<", message.TextBody);
        }

        [Fact]
        public void Build_ExplicitTextBody_IsUsedVerbatim()
        {
            OutgoingEmail email = Email() with { TextBody = "Vérifier\nhttps://app.test/fr/verify#token=x" };

            MimeMessage message = EmailMessageBuilder.Build(Settings(), email);

            Assert.Equal("Vérifier\nhttps://app.test/fr/verify#token=x", message.TextBody.ReplaceLineEndings("\n").TrimEnd());
            Assert.Contains("<a href=", message.HtmlBody);
        }

        [Fact]
        public void Build_MessageId_UsesSenderDomain()
        {
            MimeMessage message = EmailMessageBuilder.Build(Settings(), Email());

            Assert.EndsWith("@example.com", message.MessageId);
        }

        [Theory]
        [InlineData("first.last+tag@example.com")]
        [InlineData("o'brien@example.com")]
        [InlineData("User@Example.COM")]
        [InlineData("user@sub.example.co.uk")]
        [InlineData("user@xn--bcher-kva.example")]
        [InlineData("user@bücher.example")]
        public void Build_LegitimateRecipient_IsAccepted(string to)
        {
            MimeMessage message = EmailMessageBuilder.Build(Settings(), Email(to: to));

            Assert.Single(message.To.Mailboxes);
        }

        [Theory]
        [InlineData("contact@example.com", true)]
        [InlineData("  contact@example.com  ", true)]
        [InlineData("Contact <contact@example.com>", false)]
        [InlineData("contact@example.com\r\n", false)]
        [InlineData(null, false)]
        [InlineData("", false)]
        public void IsValidMailbox_AcceptsBareMailboxOnly(string? value, bool expected)
        {
            Assert.Equal(expected, EmailMessageBuilder.IsValidMailbox(value));
        }

        [Fact]
        public void SanitizeHeaderText_CollapsesWhitespace_AndHandlesNull()
        {
            Assert.Equal("a b c", EmailMessageBuilder.SanitizeHeaderText(" a \t\r\n b   c "));
            Assert.Equal(string.Empty, EmailMessageBuilder.SanitizeHeaderText(null));
        }
    }
}
