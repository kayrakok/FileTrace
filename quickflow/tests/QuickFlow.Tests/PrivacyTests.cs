using QuickFlow.Core.Clipboard;

namespace QuickFlow.Tests;

public class SensitiveContentTests
{
    [Theory]
    [InlineData("Tr0ub4dor&3", SensitiveKind.Password)]
    [InlineData("P@ssw0rd2026!", SensitiveKind.Password)]
    [InlineData("xK9#mQ2$vL", SensitiveKind.Password)]
    [InlineData("password: hunter2", SensitiveKind.Password)]
    [InlineData("şifre=Gizli123", SensitiveKind.Password)]
    [InlineData("4111 1111 1111 1111", SensitiveKind.CreditCard)]
    [InlineData("5500-0000-0000-0004", SensitiveKind.CreditCard)]
    [InlineData("TR33 0006 1005 1978 6457 8413 26", SensitiveKind.Iban)]
    [InlineData("DE89370400440532013000", SensitiveKind.Iban)]
    [InlineData("10000000146", SensitiveKind.NationalId)]
    [InlineData("482913", SensitiveKind.OneTimeCode)]
    [InlineData("-----BEGIN RSA PRIVATE KEY-----\nMIIE...\n-----END RSA PRIVATE KEY-----", SensitiveKind.PrivateKey)]
    [InlineData("-----BEGIN OPENSSH PRIVATE KEY-----", SensitiveKind.PrivateKey)]
    [InlineData("AKIAIOSFODNN7EXAMPLE", SensitiveKind.ApiToken)]
    [InlineData("ghp_abcdefghijklmnopqrstuvwxyz0123456789", SensitiveKind.ApiToken)]
    [InlineData("sk-proj-abcdefghijklmnopqrstuvwxyz", SensitiveKind.ApiToken)]
    [InlineData("eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxMjM0NTY3ODkwIn0.dozjgNryP4J3jVmNHl0w5N_XgL0n3I9PlFUP0THsR8U", SensitiveKind.Jwt)]
    public void DetectsSecrets(string text, SensitiveKind kind) => Assert.Equal(kind, SensitiveContentDetector.Detect(text));

    [Theory]
    [InlineData("Merhaba dünya, bugün toplantı saat 14:00'te.")]
    [InlineData("https://example.com/path?q=1&b=2")]
    [InlineData("ali.veli@ornek.com")]
    [InlineData(@"C:\Users\Ali\Documents\Rapor_2026.pdf")]
    [InlineData("3fa85f64-5717-4562-b3fc-2c963f66afa6")]
    [InlineData("2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824")]
    [InlineData("MyClass.Method_1")]
    [InlineData("snake_case_name")]
    [InlineData("1234567890")]
    [InlineData("4111 1111 1111 1112")] // fails Luhn
    [InlineData("12345678901")] // fails TC kimlik checksum
    [InlineData("hello")]
    [InlineData("")]
    public void KeepsOrdinaryText(string text) => Assert.Equal(SensitiveKind.None, SensitiveContentDetector.Detect(text));

    [Fact]
    public void ChecksumHelpers()
    {
        Assert.True(SensitiveContentDetector.Luhn("79927398713"));
        Assert.False(SensitiveContentDetector.Luhn("79927398710"));
        Assert.True(SensitiveContentDetector.IbanValid("GB82WEST12345698765432"));
        Assert.False(SensitiveContentDetector.IbanValid("GB82WEST12345698765433"));
        Assert.True(SensitiveContentDetector.TcKimlikValid("10000000146"));
    }
}

public class ClipboardGateTests
{
    [Fact]
    public void RespectsPolicy()
    {
        var p = new ClipboardPolicy();
        Assert.Equal(ClipDecision.Save, ClipboardGate.Evaluate(p, ClipKind.Text, "normal text", 0, "notepad.exe", false));
        Assert.Equal(ClipDecision.Sensitive, ClipboardGate.Evaluate(p, ClipKind.Text, "Tr0ub4dor&3", 0, "notepad", false));
        Assert.Equal(ClipDecision.ExcludedApp, ClipboardGate.Evaluate(p, ClipKind.Text, "anything", 0, "KeePassXC.exe", false));
        Assert.Equal(ClipDecision.ExcludedApp, ClipboardGate.Evaluate(p, ClipKind.Text, "anything", 0, "keepass", false));
        Assert.Equal(ClipDecision.MarkedPrivateBySource, ClipboardGate.Evaluate(p, ClipKind.Text, "anything", 0, "browser", true));
        Assert.Equal(ClipDecision.Empty, ClipboardGate.Evaluate(p, ClipKind.Text, "   ", 0, null, false));
        Assert.Equal(ClipDecision.TooLarge, ClipboardGate.Evaluate(p, ClipKind.Image, null, p.MaxImageBytes + 1, null, false));
        Assert.Equal(ClipDecision.Save, ClipboardGate.Evaluate(p, ClipKind.Image, null, 1000, null, false));
        p.SkipSensitive = false;
        Assert.Equal(ClipDecision.Save, ClipboardGate.Evaluate(p, ClipKind.Text, "Tr0ub4dor&3", 0, null, false));
        p.SaveImages = false;
        Assert.Equal(ClipDecision.Disabled, ClipboardGate.Evaluate(p, ClipKind.Image, null, 1000, null, false));
        p.Enabled = false;
        Assert.Equal(ClipDecision.Disabled, ClipboardGate.Evaluate(p, ClipKind.Text, "normal", 0, null, false));
    }

    [Theory]
    [InlineData("https://example.com", ClipKind.Link)]
    [InlineData("www.example.com/a", ClipKind.Link)]
    [InlineData("example text", ClipKind.Text)]
    [InlineData("javascript:alert(1)", ClipKind.Text)]
    public void ClassifiesText(string s, ClipKind k) => Assert.Equal(k, ClipItem.ClassifyText(s));
}
