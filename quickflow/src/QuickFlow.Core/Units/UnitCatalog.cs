namespace QuickFlow.Core.Units;

public enum UnitCategory
{
    Length,
    Mass,
    Temperature,
    Area,
    Volume,
    Speed,
    Data,
    Time,
    Energy,
    Pressure,
}

/// <summary>A unit: value_in_base = value * Factor + Offset (offset only for temperatures).</summary>
public sealed record UnitDef(string Id, UnitCategory Category, double Factor, string SymbolTr, string SymbolEn, string NameTr, string NameEn, double Offset = 0)
{
    public double ToBase(double v) => v * Factor + Offset;
    public double FromBase(double v) => (v - Offset) / Factor;
    public string Symbol(bool turkish) => turkish ? SymbolTr : SymbolEn;
    public string Name(bool turkish) => turkish ? NameTr : NameEn;
}

/// <summary>All supported units with Turkish and English aliases. Base units: m, kg, K, m², m³, m/s, byte, s, J, Pa.</summary>
public static class UnitCatalog
{
    private static readonly List<UnitDef> All = [];
    private static readonly Dictionary<string, UnitDef> Aliases = new(StringComparer.Ordinal);

    static UnitCatalog()
    {
        // Length (m)
        Add("mm", UnitCategory.Length, 0.001, "mm", "mm", "milimetre", "millimeter", "mm", "milimetre", "millimeter", "millimetre", "milimetreler", "millimeters");
        Add("cm", UnitCategory.Length, 0.01, "cm", "cm", "santimetre", "centimeter", "cm", "santimetre", "santim", "centimeter", "centimetre", "centimeters");
        Add("m", UnitCategory.Length, 1, "m", "m", "metre", "meter", "m", "metre", "meter", "metres", "meters");
        Add("km", UnitCategory.Length, 1000, "km", "km", "kilometre", "kilometer", "km", "kilometre", "kilometer", "kilometres", "kilometers");
        Add("in", UnitCategory.Length, 0.0254, "inç", "in", "inç", "inch", "in", "inch", "inches", "inc", "inç", "\"");
        Add("ft", UnitCategory.Length, 0.3048, "ft", "ft", "fit", "foot", "ft", "foot", "feet", "fit", "'");
        Add("yd", UnitCategory.Length, 0.9144, "yd", "yd", "yarda", "yard", "yd", "yard", "yards", "yarda");
        Add("mi", UnitCategory.Length, 1609.344, "mil", "mi", "mil", "mile", "mi", "mile", "miles", "mil");
        Add("nmi", UnitCategory.Length, 1852, "deniz mili", "nmi", "deniz mili", "nautical mile", "nmi", "nautical mile", "nauticalmile", "deniz mili", "denizmili");
        Add("um", UnitCategory.Length, 1e-6, "µm", "µm", "mikrometre", "micrometer", "um", "µm", "μm", "mikrometre", "micrometer", "micron");
        Add("nm", UnitCategory.Length, 1e-9, "nm", "nm", "nanometre", "nanometer", "nanometre", "nanometer");

        // Mass (kg)
        Add("mg", UnitCategory.Mass, 1e-6, "mg", "mg", "miligram", "milligram", "mg", "miligram", "milligram", "milligrams");
        Add("g", UnitCategory.Mass, 0.001, "g", "g", "gram", "gram", "g", "gr", "gram", "grams", "gramme");
        Add("kg", UnitCategory.Mass, 1, "kg", "kg", "kilogram", "kilogram", "kg", "kilo", "kilogram", "kilograms", "kilogramme");
        Add("t", UnitCategory.Mass, 1000, "ton", "t", "ton", "tonne", "t", "ton", "tonne", "tonnes", "tons");
        Add("lb", UnitCategory.Mass, 0.45359237, "lb", "lb", "libre", "pound", "lb", "lbs", "pound", "pounds", "libre");
        Add("oz", UnitCategory.Mass, 0.028349523125, "ons", "oz", "ons", "ounce", "oz", "ounce", "ounces", "ons");
        Add("st", UnitCategory.Mass, 6.35029318, "st", "st", "stone", "stone", "st", "stone", "stones");
        Add("ct", UnitCategory.Mass, 0.0002, "kr", "ct", "kırat", "carat", "ct", "carat", "kırat", "kirat");

        // Temperature (K)
        Add("c", UnitCategory.Temperature, 1, "°C", "°C", "santigrat", "Celsius", "c", "°c", "ºc", "celsius", "santigrat", "derece", "degc", 273.15);
        Add("f", UnitCategory.Temperature, 5.0 / 9.0, "°F", "°F", "fahrenhayt", "Fahrenheit", "f", "°f", "ºf", "fahrenheit", "fahrenhayt", "degf", 273.15 - 32 * 5.0 / 9.0);
        Add("k", UnitCategory.Temperature, 1, "K", "K", "kelvin", "kelvin", "k", "kelvin");

        // Area (m²)
        Add("mm2", UnitCategory.Area, 1e-6, "mm²", "mm²", "milimetre kare", "square millimeter", "mm2", "mm²", "sqmm");
        Add("cm2", UnitCategory.Area, 1e-4, "cm²", "cm²", "santimetre kare", "square centimeter", "cm2", "cm²", "sqcm", "santimetrekare");
        Add("m2", UnitCategory.Area, 1, "m²", "m²", "metrekare", "square meter", "m2", "m²", "sqm", "metrekare", "metre kare", "square meter", "square metre", "square meters", "squaremeter");
        Add("km2", UnitCategory.Area, 1e6, "km²", "km²", "kilometrekare", "square kilometer", "km2", "km²", "sqkm", "kilometrekare", "kilometre kare", "square kilometer", "square kilometre");
        Add("ha", UnitCategory.Area, 1e4, "ha", "ha", "hektar", "hectare", "ha", "hektar", "hectare", "hectares");
        Add("donum", UnitCategory.Area, 1000, "dönüm", "dönüm", "dönüm", "dönüm (1000 m²)", "dönüm", "donum", "dekar", "daa");
        Add("acre", UnitCategory.Area, 4046.8564224, "akre", "acre", "akre", "acre", "acre", "acres", "akre", "ac");
        Add("ft2", UnitCategory.Area, 0.09290304, "ft²", "ft²", "fit kare", "square foot", "ft2", "ft²", "sqft", "square foot", "square feet");
        Add("in2", UnitCategory.Area, 0.00064516, "inç²", "in²", "inç kare", "square inch", "in2", "in²", "sqin", "square inch", "square inches");
        Add("mi2", UnitCategory.Area, 2589988.110336, "mil²", "mi²", "mil kare", "square mile", "mi2", "mi²", "sqmi", "square mile", "square miles");

        // Volume (m³)
        Add("ml", UnitCategory.Volume, 1e-6, "ml", "ml", "mililitre", "milliliter", "ml", "mililitre", "milliliter", "millilitre", "milliliters");
        Add("cl", UnitCategory.Volume, 1e-5, "cl", "cl", "santilitre", "centiliter", "cl", "santilitre", "centiliter");
        Add("l", UnitCategory.Volume, 1e-3, "l", "l", "litre", "liter", "l", "lt", "litre", "liter", "litres", "liters");
        Add("m3", UnitCategory.Volume, 1, "m³", "m³", "metreküp", "cubic meter", "m3", "m³", "metreküp", "metre küp", "cubic meter", "cubic metre", "cubic meters");
        Add("cm3", UnitCategory.Volume, 1e-6, "cm³", "cm³", "santimetreküp", "cubic centimeter", "cm3", "cm³", "cc");
        Add("gal", UnitCategory.Volume, 0.003785411784, "galon", "gal", "ABD galonu", "US gallon", "gal", "gallon", "gallons", "galon");
        Add("galuk", UnitCategory.Volume, 0.00454609, "İng. galon", "imp gal", "İngiliz galonu", "imperial gallon", "imperial gallon", "imp gal", "galuk", "ukgal");
        Add("qt", UnitCategory.Volume, 0.000946352946, "qt", "qt", "quart", "US quart", "qt", "quart", "quarts");
        Add("pt", UnitCategory.Volume, 0.000473176473, "pint", "pt", "pint", "US pint", "pt", "pint", "pints");
        Add("cup", UnitCategory.Volume, 0.0002365882365, "su bardağı (ABD)", "cup", "ABD ölçü bardağı", "US cup", "cup", "cups", "bardak");
        Add("floz", UnitCategory.Volume, 2.95735295625e-5, "fl oz", "fl oz", "sıvı ons", "US fluid ounce", "floz", "fl oz", "fluid ounce", "fluid ounces");
        Add("tbsp", UnitCategory.Volume, 1.478676478125e-5, "yemek kaşığı", "tbsp", "yemek kaşığı", "tablespoon", "tbsp", "tablespoon", "tablespoons", "yemek kaşığı", "yk");
        Add("tsp", UnitCategory.Volume, 4.92892159375e-6, "çay kaşığı", "tsp", "çay kaşığı", "teaspoon", "tsp", "teaspoon", "teaspoons", "çay kaşığı", "çk");

        // Speed (m/s)
        Add("mps", UnitCategory.Speed, 1, "m/s", "m/s", "metre/saniye", "meters per second", "m/s", "mps", "m/sn");
        Add("kmh", UnitCategory.Speed, 1000.0 / 3600, "km/sa", "km/h", "kilometre/saat", "kilometers per hour", "km/h", "kmh", "kph", "km/sa", "kmsa", "kmph", "km/saat");
        Add("mph", UnitCategory.Speed, 0.44704, "mil/sa", "mph", "mil/saat", "miles per hour", "mph", "mi/h", "mil/sa", "mil/saat");
        Add("kn", UnitCategory.Speed, 1852.0 / 3600, "knot", "kn", "knot (deniz mili/saat)", "knot", "kn", "kt", "knot", "knots", "kts", "deniz mili/saat");
        Add("fps", UnitCategory.Speed, 0.3048, "ft/s", "ft/s", "fit/saniye", "feet per second", "ft/s", "fps");
        Add("mach", UnitCategory.Speed, 340.29, "Mach", "Mach", "Mach (deniz seviyesi)", "Mach (sea level)", "mach");

        // Data (byte). "kb/mb/gb" are decimal (1000) like disk makers and Windows' network speeds; KiB/MiB/GiB are binary.
        Add("bit", UnitCategory.Data, 0.125, "bit", "bit", "bit", "bit", "bit", "bits");
        Add("byte", UnitCategory.Data, 1, "B", "B", "bayt", "byte", "b", "byte", "bytes", "bayt");
        Add("kb", UnitCategory.Data, 1e3, "KB", "KB", "kilobayt", "kilobyte", "kb", "kilobyte", "kilobytes", "kilobayt");
        Add("mb", UnitCategory.Data, 1e6, "MB", "MB", "megabayt", "megabyte", "mb", "megabyte", "megabytes", "megabayt");
        Add("gb", UnitCategory.Data, 1e9, "GB", "GB", "gigabayt", "gigabyte", "gb", "gigabyte", "gigabytes", "gigabayt");
        Add("tb", UnitCategory.Data, 1e12, "TB", "TB", "terabayt", "terabyte", "tb", "terabyte", "terabytes", "terabayt");
        Add("pb", UnitCategory.Data, 1e15, "PB", "PB", "petabayt", "petabyte", "pb", "petabyte", "petabytes", "petabayt");
        Add("kib", UnitCategory.Data, 1024, "KiB", "KiB", "kibibayt", "kibibyte", "kib", "kibibyte");
        Add("mib", UnitCategory.Data, 1048576, "MiB", "MiB", "mebibayt", "mebibyte", "mib", "mebibyte");
        Add("gib", UnitCategory.Data, 1073741824, "GiB", "GiB", "gibibayt", "gibibyte", "gib", "gibibyte");
        Add("tib", UnitCategory.Data, 1099511627776, "TiB", "TiB", "tebibayt", "tebibyte", "tib", "tebibyte");
        Add("kbit", UnitCategory.Data, 125, "kbit", "kbit", "kilobit", "kilobit", "kbit", "kilobit", "kbps");
        Add("mbit", UnitCategory.Data, 125000, "Mbit", "Mbit", "megabit", "megabit", "mbit", "megabit", "mbps");
        Add("gbit", UnitCategory.Data, 125000000, "Gbit", "Gbit", "gigabit", "gigabit", "gbit", "gigabit", "gbps");

        // Time (s)
        Add("ms", UnitCategory.Time, 0.001, "ms", "ms", "milisaniye", "millisecond", "msn", "milisaniye", "millisecond", "milliseconds", "msec");
        Add("s", UnitCategory.Time, 1, "sn", "s", "saniye", "second", "s", "sn", "sec", "secs", "saniye", "second", "seconds");
        Add("min", UnitCategory.Time, 60, "dk", "min", "dakika", "minute", "min", "mins", "dk", "dak", "dakika", "minute", "minutes");
        Add("h", UnitCategory.Time, 3600, "sa", "h", "saat", "hour", "h", "hr", "hrs", "sa", "saat", "hour", "hours");
        Add("day", UnitCategory.Time, 86400, "gün", "d", "gün", "day", "d", "day", "days", "gün", "gun");
        Add("week", UnitCategory.Time, 604800, "hafta", "wk", "hafta", "week", "wk", "week", "weeks", "hafta");
        Add("month", UnitCategory.Time, 2629746, "ay", "mo", "ay (ortalama)", "month (average)", "mo", "month", "months", "ay");
        Add("year", UnitCategory.Time, 31556952, "yıl", "yr", "yıl (ortalama)", "year (average)", "yr", "year", "years", "yıl", "yil", "sene");

        // Energy (J)
        Add("j", UnitCategory.Energy, 1, "J", "J", "joule", "joule", "j", "joule", "joules", "jul");
        Add("kj", UnitCategory.Energy, 1000, "kJ", "kJ", "kilojoule", "kilojoule", "kj", "kilojoule", "kilojoules");
        Add("mj", UnitCategory.Energy, 1e6, "MJ", "MJ", "megajoule", "megajoule", "mj", "megajoule");
        Add("cal", UnitCategory.Energy, 4.184, "cal", "cal", "kalori", "calorie", "cal", "calorie", "calories", "kalori");
        Add("kcal", UnitCategory.Energy, 4184, "kcal", "kcal", "kilokalori", "kilocalorie", "kcal", "kilocalorie", "kilocalories", "kilokalori");
        Add("wh", UnitCategory.Energy, 3600, "Wh", "Wh", "watt saat", "watt-hour", "wh", "watthour");
        Add("kwh", UnitCategory.Energy, 3.6e6, "kWh", "kWh", "kilowatt saat", "kilowatt-hour", "kwh", "kilowatthour");
        Add("btu", UnitCategory.Energy, 1055.05585262, "BTU", "BTU", "BTU", "BTU", "btu");
        Add("ev", UnitCategory.Energy, 1.602176634e-19, "eV", "eV", "elektronvolt", "electronvolt", "ev", "electronvolt", "elektronvolt");

        // Pressure (Pa)
        Add("pa", UnitCategory.Pressure, 1, "Pa", "Pa", "pascal", "pascal", "pa", "pascal");
        Add("hpa", UnitCategory.Pressure, 100, "hPa", "hPa", "hektopascal", "hectopascal", "hpa", "hectopascal", "hektopaskal");
        Add("kpa", UnitCategory.Pressure, 1000, "kPa", "kPa", "kilopascal", "kilopascal", "kpa", "kilopascal");
        Add("mpa", UnitCategory.Pressure, 1e6, "MPa", "MPa", "megapascal", "megapascal", "mpa", "megapascal");
        Add("bar", UnitCategory.Pressure, 1e5, "bar", "bar", "bar", "bar", "bar", "bars");
        Add("mbar", UnitCategory.Pressure, 100, "mbar", "mbar", "milibar", "millibar", "mbar", "milibar", "millibar");
        Add("atm", UnitCategory.Pressure, 101325, "atm", "atm", "atmosfer", "atmosphere", "atm", "atmosfer", "atmosphere");
        Add("psi", UnitCategory.Pressure, 6894.757293168, "psi", "psi", "psi", "psi", "psi");
        Add("mmhg", UnitCategory.Pressure, 133.322387415, "mmHg", "mmHg", "milimetre cıva", "millimeter of mercury", "mmhg");
        Add("torr", UnitCategory.Pressure, 101325.0 / 760, "Torr", "Torr", "torr", "torr", "torr");
    }

    private static void Add(string id, UnitCategory cat, double factor, string symTr, string symEn, string nameTr, string nameEn, params object[] aliasesAndOffset)
    {
        var offset = 0.0;
        var aliases = new List<string>();
        foreach (var a in aliasesAndOffset)
        {
            if (a is double d) offset = d;
            else if (a is string s) aliases.Add(s);
        }
        var def = new UnitDef(id, cat, factor, symTr, symEn, nameTr, nameEn, offset);
        All.Add(def);
        foreach (var alias in aliases.Append(id))
        {
            var key = Key(alias);
            Aliases.TryAdd(key, def);
        }
    }

    private static string Key(string s) => s.Trim().ToLowerInvariant().Replace("ı", "i").Replace("ş", "s").Replace("ğ", "g")
        .Replace("ç", "c").Replace("ö", "o").Replace("ü", "u").Replace("İ".ToLowerInvariant(), "i");

    public static IReadOnlyList<UnitDef> Units => All;

    public static IEnumerable<UnitDef> InCategory(UnitCategory c) => All.Where(u => u.Category == c);

    public static UnitDef? Find(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var key = Key(text);
        if (Aliases.TryGetValue(key, out var u)) return u;
        // Plural forms not listed ("kms", "metreler").
        if (key.EndsWith("ler") || key.EndsWith("lar"))
            if (Aliases.TryGetValue(key[..^3], out u)) return u;
        if (key.EndsWith('s') && key.Length > 2 && Aliases.TryGetValue(key[..^1], out u)) return u;
        return null;
    }

    public static UnitDef Get(string id) => All.First(u => u.Id == id);
}
