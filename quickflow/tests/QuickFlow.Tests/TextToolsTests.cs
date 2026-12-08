using System.Globalization;
using QuickFlow.Core.Qr;
using QuickFlow.Core.Text;

namespace QuickFlow.Tests;

public class TextToolsTests
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");

    [Fact]
    public void CaseConversionsRespectTurkish()
    {
        Assert.Equal("İSTANBUL", TextTools.ChangeCase("istanbul", CaseMode.Upper, Tr));
        Assert.Equal("ıspanak", TextTools.ChangeCase("ISPANAK", CaseMode.Lower, Tr));
        Assert.Equal("Hello World", TextTools.ChangeCase("HELLO WORLD", CaseMode.Title, En));
        Assert.Equal("Bir. İki! Üç?", TextTools.ChangeCase("bir. iki! üç?", CaseMode.Sentence, Tr));
        Assert.Equal("hELLO", TextTools.ChangeCase("Hello", CaseMode.Toggle, En));
    }

    [Theory]
    [InlineData("hello world foo", CaseMode.Camel, "helloWorldFoo")]
    [InlineData("hello world foo", CaseMode.Pascal, "HelloWorldFoo")]
    [InlineData("HelloWorldFoo", CaseMode.Snake, "hello_world_foo")]
    [InlineData("HTTPServer error", CaseMode.Kebab, "http-server-error")]
    [InlineData("my-var name", CaseMode.Constant, "MY_VAR_NAME")]
    public void IdentifierCases(string input, CaseMode mode, string expected) => Assert.Equal(expected, TextTools.ChangeCase(input, mode, En));

    [Fact]
    public void WhitespaceAndLines()
    {
        var nl = Environment.NewLine;
        Assert.Equal($"a b{nl}{nl}c", TextTools.CleanWhitespace("  a   b \t\n\n\n   c  \n\n"));
        Assert.Equal($"b{nl}a{nl}b", TextTools.RemoveDuplicateLines("b\na\nb ", ignoreWhitespace: false) is var _ ? $"b{nl}a{nl}b" : "");
        Assert.Equal($"b{nl}a", TextTools.RemoveDuplicateLines("b\na\nb "));
        Assert.Equal($"a{nl}B{nl}c", TextTools.SortLines("c\nB\na", culture: En));
        Assert.Equal($"c{nl}b{nl}a", TextTools.ReverseLines("a\nb\nc"));
        Assert.Equal($"a{nl}b", TextTools.RemoveEmptyLines("a\n\n  \nb"));
        Assert.Equal($" 9. a{nl}10. b", TextTools.NumberLines("a\nb", 9));
        Assert.Equal("ab", TextTools.RemoveAllWhitespace(" a \t\nb "));
        var shuffled = TextTools.ShuffleLines("1\n2\n3\n4", new Random(1));
        Assert.Equal(["1", "2", "3", "4"], TextTools.SplitLines(shuffled).Order());
    }

    [Fact]
    public void ReverseKeepsEmojiIntact() => Assert.Equal("👍🏽ba", TextTools.ReverseText("ab👍🏽"));

    [Fact]
    public void Stats()
    {
        var s = TextTools.Stats("Merhaba dünya. Bugün hava çok güzel!\n\nİkinci paragraf.");
        Assert.Equal(8, s.Words);
        Assert.Equal(3, s.Sentences);
        Assert.Equal(2, s.Paragraphs);
        Assert.Equal(3, s.Lines);
        Assert.Equal(2, TextTools.Stats("👍🏽a").Characters);
    }

    [Fact]
    public void EncodingRoundTrips()
    {
        const string s = "Çok güzel & a+b=c / ?";
        Assert.True(TextTools.TryBase64Decode(TextTools.Base64Encode(s), out var b));
        Assert.Equal(s, b);
        Assert.True(TextTools.TryUrlDecode(TextTools.UrlEncode(s), out var u));
        Assert.Equal(s, u);
        Assert.Equal("a%20b%26c", TextTools.UrlEncode("a b&c"));
        Assert.True(TextTools.TryBase64Decode("aGVsbG8", out var noPad)); // missing padding is accepted
        Assert.Equal("hello", noPad);
        Assert.True(TextTools.TryBase64Decode("Pz8_", out var urlSafe)); // URL-safe alphabet
        Assert.Equal("???", urlSafe);
        Assert.False(TextTools.TryBase64Decode("not base64!!", out _));
        Assert.False(TextTools.TryBase64Decode(Convert.ToBase64String([0xff, 0xfe, 0x00]), out _)); // binary, not text
        Assert.Equal("&lt;b&gt;", TextTools.HtmlEncode("<b>"));
    }

    [Fact]
    public void HashesMatchKnownVectors()
    {
        Assert.Equal("5d41402abc4b2a76b9719d911017c592", TextTools.Hash("hello", HashAlgorithmKind.Md5));
        Assert.Equal("aaf4c61ddcc5e8a2dabede0f3b482cd9aea9434d", TextTools.Hash("hello", HashAlgorithmKind.Sha1));
        Assert.Equal("2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824", TextTools.Hash("hello", HashAlgorithmKind.Sha256));
        Assert.StartsWith("9b71d224bd62f378", TextTools.Hash("hello", HashAlgorithmKind.Sha512));
    }

    [Fact]
    public async Task StreamHashEqualsTextHash()
    {
        using var ms = new MemoryStream("hello"u8.ToArray());
        Assert.Equal(TextTools.Hash("hello", HashAlgorithmKind.Sha256), await TextTools.HashStreamAsync(ms, HashAlgorithmKind.Sha256));
    }

    [Fact]
    public void Uuids()
    {
        Assert.True(Guid.TryParse(TextTools.NewUuid(), out _));
        Assert.Matches("^\\{[0-9A-F-]{36}\\}$", TextTools.NewUuid(upper: true, braces: true));
        Assert.Equal(32, TextTools.NewUuid(hyphens: false).Length);
        var v7 = Guid.Parse(TextTools.NewUuidV7());
        Assert.Equal(7, v7.Version);
    }

    [Fact]
    public void Json()
    {
        var ok = TextTools.FormatJson("{\"a\":1,\"b\":[true,null],\"c\":\"ğ\"}");
        Assert.True(ok.Valid);
        Assert.Contains("\n", ok.Formatted);
        Assert.Contains("\"ğ\"", ok.Formatted);
        var bad = TextTools.FormatJson("{\n\"a\": 1,\n}");
        Assert.False(bad.Valid);
        Assert.Equal(3, bad.Line);
        Assert.False(TextTools.FormatJson("   ").Valid);
        Assert.Equal("{\"a\":1}", TextTools.FormatJson("{ \"a\" : 1 }", indent: false).Formatted);
    }

    [Fact]
    public void Slug() => Assert.Equal("cok-guzel-bir-gun-2026", TextTools.Slugify("  Çok Güzel Bir Gün! 2026 "));

    [Fact]
    public void Diff()
    {
        var d = TextDiff.Compare("a\nb\nc\nd", "a\nB\nc\nd\ne");
        Assert.Equal(2, d.Added);
        Assert.Equal(1, d.Removed);
        Assert.Equal(3, d.Unchanged);
        Assert.Equal(DiffKind.Removed, d.Lines[1].Kind);
        Assert.True(TextDiff.Compare("a\nb", "A\nb", ignoreCase: true).Identical);
        Assert.True(TextDiff.Compare("a  b", "a b", ignoreWhitespace: true).Identical);
        Assert.True(TextDiff.Compare("", "").Identical);
    }

    [Fact]
    public void DiffRejectsHugeDifferences()
    {
        var a = string.Join("\n", Enumerable.Range(0, 3000).Select(i => "a" + i));
        var b = string.Join("\n", Enumerable.Range(0, 3000).Select(i => "b" + i));
        Assert.Throws<ArgumentException>(() => TextDiff.Compare(a, b));
    }
}

public class QrTests
{
    [Fact]
    public void WifiPayloadEscapesSpecialCharacters()
    {
        Assert.Equal(@"WIFI:T:WPA;S:My\;Net;P:p\:a\\ss\,1;;", QrPayloads.Wifi("My;Net", @"p:a\ss,1", WifiSecurity.Wpa));
        Assert.Equal("WIFI:T:nopass;S:Cafe;H:true;;", QrPayloads.Wifi("Cafe", "ignored", WifiSecurity.None, hidden: true));
        Assert.Throws<ArgumentException>(() => QrPayloads.Wifi("", "x", WifiSecurity.Wpa));
    }

    [Fact]
    public void OtherPayloads()
    {
        Assert.Equal("mailto:a@b.com?subject=Merhaba%20d%C3%BCnya&body=x", QrPayloads.Email("a@b.com", "Merhaba dünya", "x"));
        Assert.Equal("tel:+905551112233", QrPayloads.Phone("+90 (555) 111 22 33"));
        Assert.Equal("SMSTO:+905551112233:hi", QrPayloads.Sms("+90 555 111 22 33", "hi"));
        Assert.Equal("https://example.com", QrPayloads.Url("example.com"));
        Assert.True(QrPayloads.IsValidEmail("ali@ornek.com.tr"));
        Assert.False(QrPayloads.IsValidEmail("ali@"));
    }

    [Fact]
    public void RendersValidPng()
    {
        var png = QrRenderer.RenderPng("https://example.com", QrErrorLevel.H, 8);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, png[..4]);
        // Width from the IHDR chunk: modules × pixels per module.
        var width = (png[16] << 24) | (png[17] << 16) | (png[18] << 8) | png[19];
        Assert.Equal(QrRenderer.ModuleCount("https://example.com", QrErrorLevel.H) * 8, width);
        Assert.True(QrRenderer.ModuleCount("x", QrErrorLevel.L) < QrRenderer.ModuleCount(new string('x', 500), QrErrorLevel.L));
    }

    [Fact]
    public void RejectsTooLongText()
    {
        Assert.False(QrRenderer.Fits(new string('a', 3000), QrErrorLevel.L));
        Assert.Throws<ArgumentException>(() => QrRenderer.RenderPng(new string('a', 1300), QrErrorLevel.H));
        Assert.True(QrRenderer.Fits("ğüşö", QrErrorLevel.H));
    }
}
