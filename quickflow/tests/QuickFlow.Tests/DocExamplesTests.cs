using QuickFlow.Core.Commands;
using QuickFlow.Core.Localization;

namespace QuickFlow.Tests;

/// <summary>Every example printed in README.md, README.en.md, docs/KULLANIM.md and docs/USER_GUIDE.md must work.</summary>
public class DocExamplesTests : IClassFixture<LauncherFixture>
{
    private readonly LauncherFixture _f;
    public DocExamplesTests(LauncherFixture f) => _f = f;

    [Theory]
    // Turkish guide
    [InlineData("= 2^10", ResultCategory.Calculation, "1.024")]
    [InlineData("hesap 18% of 250", ResultCategory.Calculation, "45")]
    [InlineData("250 + 18%", ResultCategory.Calculation, "295")]
    [InlineData("bugün + 45 gün", ResultCategory.Calculation, null)]
    [InlineData("01.01.2026 - 30.06.2026", ResultCategory.Calculation, null)]
    [InlineData("kredi 100000 3 12", ResultCategory.Calculation, null)]
    [InlineData("kdv 1500", ResultCategory.Calculation, null)]
    [InlineData("indirim 800 25", ResultCategory.Calculation, "600")]
    [InlineData("5 lb kg", ResultCategory.Conversion, "2,267962")]
    [InlineData("72 f c", ResultCategory.Conversion, "22,2")]
    [InlineData("1 gb mb", ResultCategory.Conversion, "1.000")]
    [InlineData("50 € $", ResultCategory.Currency, null)]
    [InlineData("kur eur", ResultCategory.Currency, null)]
    [InlineData("slug Merhaba Dünya", ResultCategory.Text, "merhaba-dunya")]
    [InlineData("timer 1s30dk çay", ResultCategory.Timer, null)]
    [InlineData("kronometre", ResultCategory.Timer, null)]
    [InlineData("not yarın faturayı öde", ResultCategory.Note, null)]
    [InlineData("qr https://example.com", ResultCategory.Qr, null)]
    public void TurkishExamples(string query, ResultCategory category, string? contains) => Check(query, category, contains, AppLanguage.Turkish);

    [Theory]
    // English guide
    [InlineData("calc 18% of 250", ResultCategory.Calculation, "45")]
    [InlineData("today + 45 days", ResultCategory.Calculation, null)]
    [InlineData("2026-01-01 to 2026-06-30", ResultCategory.Calculation, null)]
    [InlineData("loan 100000 30 12", ResultCategory.Calculation, null)]
    [InlineData("vat 1500", ResultCategory.Calculation, null)]
    [InlineData("discount 800 25", ResultCategory.Calculation, "600")]
    [InlineData("10 km mile", ResultCategory.Conversion, "6.213712")]
    [InlineData("100 usd eur", ResultCategory.Currency, null)]
    [InlineData("fx eur", ResultCategory.Currency, null)]
    [InlineData("slug Hello World", ResultCategory.Text, "hello-world")]
    [InlineData("timer 1h30m tea", ResultCategory.Timer, null)]
    [InlineData("stopwatch", ResultCategory.Timer, null)]
    [InlineData("note new idea", ResultCategory.Note, null)]
    [InlineData("file rapor.pdf", ResultCategory.File, "rapor.pdf")]
    [InlineData("g wpf binding", ResultCategory.Web, null)]
    public void EnglishExamples(string query, ResultCategory category, string? contains) => Check(query, category, contains, AppLanguage.English);

    private void Check(string query, ResultCategory category, string? contains, AppLanguage lang)
    {
        var results = _f.Search(query, lang);
        Assert.NotEmpty(results);
        var top = results[0];
        Assert.True(top.Category == category, $"'{query}' → {top.Category}: {top.Title}");
        if (contains is not null) Assert.Contains(contains, top.Title);
    }

    [Fact]
    public void DateUntilExamplesWork()
    {
        var tr = _f.Search("yılbaşına kaç gün");
        var en = _f.Search("days until 2027-01-01", AppLanguage.English);
        Assert.Contains(tr, r => r.Category == ResultCategory.Calculation);
        Assert.Contains(en, r => r.Category == ResultCategory.Calculation);
    }
}
