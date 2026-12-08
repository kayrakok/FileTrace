using QuickFlow.Core.Units;

namespace QuickFlow.Tests;

public class UnitConversionTests
{
    private static double Conv(double v, string from, string to) => UnitConverter.Convert(v, UnitCatalog.Find(from)!, UnitCatalog.Find(to)!);

    [Theory]
    [InlineData(10, "km", "mi", 6.21371192)]
    [InlineData(1, "mi", "km", 1.609344)]
    [InlineData(1, "in", "cm", 2.54)]
    [InlineData(1, "ft", "m", 0.3048)]
    [InlineData(1, "nmi", "m", 1852)]
    [InlineData(1, "kg", "lb", 2.20462262)]
    [InlineData(16, "oz", "lb", 1)]
    [InlineData(1, "ton", "kg", 1000)]
    [InlineData(100, "c", "f", 212)]
    [InlineData(32, "f", "c", 0)]
    [InlineData(-40, "c", "f", -40)]
    [InlineData(0, "c", "k", 273.15)]
    [InlineData(0, "k", "f", -459.67)]
    [InlineData(1, "ha", "m2", 10000)]
    [InlineData(1, "dönüm", "m2", 1000)]
    [InlineData(1, "acre", "m2", 4046.8564224)]
    [InlineData(1, "km2", "ha", 100)]
    [InlineData(1, "l", "ml", 1000)]
    [InlineData(1, "gal", "l", 3.785411784)]
    [InlineData(1, "m3", "l", 1000)]
    [InlineData(100, "km/h", "m/s", 27.7777778)]
    [InlineData(60, "mph", "km/h", 96.56064)]
    [InlineData(1, "knot", "km/h", 1.852)]
    [InlineData(1, "gb", "mb", 1000)]
    [InlineData(1, "gib", "mib", 1024)]
    [InlineData(1, "byte", "bit", 8)]
    [InlineData(100, "mbps", "mb", 12.5)]
    [InlineData(1, "h", "min", 60)]
    [InlineData(1, "day", "h", 24)]
    [InlineData(1, "week", "day", 7)]
    [InlineData(90, "min", "h", 1.5)]
    [InlineData(1, "kwh", "j", 3.6e6)]
    [InlineData(1, "kcal", "kj", 4.184)]
    [InlineData(1, "atm", "pa", 101325)]
    [InlineData(1, "bar", "psi", 14.5037738)]
    [InlineData(760, "mmhg", "atm", 0.99999999)]
    public void Converts(double v, string from, string to, double expected) => Assert.Equal(expected, Conv(v, from, to), 6);

    [Theory]
    [InlineData(1, "km", "mi")]
    [InlineData(37, "c", "f")]
    [InlineData(5, "gib", "gb")]
    [InlineData(3, "psi", "kpa")]
    [InlineData(12, "acre", "donum")]
    public void RoundTripsBothDirections(double v, string a, string b) => Assert.Equal(v, Conv(Conv(v, a, b), b, a), 9);

    [Theory]
    [InlineData("10 km mile", "km", "mi", 10)]
    [InlineData("10km to mi", "km", "mi", 10)]
    [InlineData("10 km in miles", "km", "mi", 10)]
    [InlineData("10 in cm", "in", "cm", 10)]
    [InlineData("10 in in cm", "in", "cm", 10)]
    [InlineData("100 f c", "f", "c", 100)]
    [InlineData("5 metre kaç inç", "m", "in", 5)]
    [InlineData("1,5 gb mb", "gb", "mb", 1.5)]
    [InlineData("2 metrekare ft2", "m2", "ft2", 2)]
    [InlineData("3 square meter sqft", "m2", "ft2", 3)]
    [InlineData("120 km/h mph", "kmh", "mph", 120)]
    [InlineData("-5 °C °F", "c", "f", -5)]
    [InlineData("10 km = ? mi", "km", "mi", 10)]
    [InlineData("2 saat dakika", "h", "min", 2)]
    public void ParsesQueries(string q, string from, string to, double value)
    {
        var r = UnitConverter.Parse(q);
        Assert.NotNull(r);
        Assert.Equal(from, r.From.Id);
        Assert.Equal(to, r.To!.Id);
        Assert.Equal(value, r.Value, 9);
    }

    [Fact]
    public void SourceOnlyGivesSuggestions()
    {
        var r = UnitConverter.Parse("10 km")!;
        Assert.Null(r.To);
        Assert.Contains(UnitConverter.SuggestedTargets(r.From), u => u.Id == "mi");
    }

    [Theory]
    [InlineData("10 km kg")]
    [InlineData("hello")]
    [InlineData("10 apples oranges")]
    [InlineData("100 usd try")]
    public void RejectsNonConversions(string q)
    {
        var r = UnitConverter.Parse(q);
        Assert.True(r is null || r.To is null && q != "10 km kg");
        if (q == "10 km kg") Assert.Null(r);
    }

    [Fact]
    public void EveryCategoryHasUnitsAndUniqueIds()
    {
        foreach (var c in Enum.GetValues<UnitCategory>()) Assert.True(UnitCatalog.InCategory(c).Count() >= 3, c.ToString());
        Assert.Equal(UnitCatalog.Units.Count, UnitCatalog.Units.Select(u => u.Id).Distinct().Count());
    }
}
