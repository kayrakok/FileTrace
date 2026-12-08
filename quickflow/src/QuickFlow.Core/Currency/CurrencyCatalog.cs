namespace QuickFlow.Core.Currency;

public sealed record CurrencyInfo(string Code, string NameTr, string NameEn, string Symbol, int Decimals = 2);

public static class CurrencyCatalog
{
    public static readonly IReadOnlyList<CurrencyInfo> All =
    [
        new("TRY", "Türk lirası", "Turkish lira", "₺"),
        new("USD", "ABD doları", "US dollar", "$"),
        new("EUR", "Euro", "Euro", "€"),
        new("GBP", "İngiliz sterlini", "British pound", "£"),
        new("CHF", "İsviçre frangı", "Swiss franc", "CHF"),
        new("JPY", "Japon yeni", "Japanese yen", "¥", 0),
        new("CNY", "Çin yuanı", "Chinese yuan", "CN¥"),
        new("RUB", "Rus rublesi", "Russian ruble", "₽"),
        new("CAD", "Kanada doları", "Canadian dollar", "C$"),
        new("AUD", "Avustralya doları", "Australian dollar", "A$"),
        new("NZD", "Yeni Zelanda doları", "New Zealand dollar", "NZ$"),
        new("SEK", "İsveç kronu", "Swedish krona", "kr"),
        new("NOK", "Norveç kronu", "Norwegian krone", "kr"),
        new("DKK", "Danimarka kronu", "Danish krone", "kr"),
        new("PLN", "Polonya zlotisi", "Polish złoty", "zł"),
        new("CZK", "Çek korunası", "Czech koruna", "Kč"),
        new("HUF", "Macar forinti", "Hungarian forint", "Ft"),
        new("RON", "Romen leyi", "Romanian leu", "lei"),
        new("BGN", "Bulgar levası", "Bulgarian lev", "лв"),
        new("ISK", "İzlanda kronu", "Icelandic króna", "kr", 0),
        new("SAR", "Suudi riyali", "Saudi riyal", "﷼"),
        new("AED", "BAE dirhemi", "UAE dirham", "د.إ"),
        new("QAR", "Katar riyali", "Qatari riyal", "QR"),
        new("KWD", "Kuveyt dinarı", "Kuwaiti dinar", "KD", 3),
        new("AZN", "Azerbaycan manatı", "Azerbaijani manat", "₼"),
        new("GEL", "Gürcistan larisi", "Georgian lari", "₾"),
        new("UAH", "Ukrayna grivnası", "Ukrainian hryvnia", "₴"),
        new("INR", "Hindistan rupisi", "Indian rupee", "₹"),
        new("KRW", "Güney Kore wonu", "South Korean won", "₩", 0),
        new("HKD", "Hong Kong doları", "Hong Kong dollar", "HK$"),
        new("SGD", "Singapur doları", "Singapore dollar", "S$"),
        new("BRL", "Brezilya reali", "Brazilian real", "R$"),
        new("MXN", "Meksika pesosu", "Mexican peso", "MX$"),
        new("ZAR", "Güney Afrika randı", "South African rand", "R"),
        new("IDR", "Endonezya rupisi", "Indonesian rupiah", "Rp", 0),
        new("ILS", "İsrail şekeli", "Israeli shekel", "₪"),
        new("MYR", "Malezya ringgiti", "Malaysian ringgit", "RM"),
        new("PHP", "Filipin pesosu", "Philippine peso", "₱"),
        new("THB", "Tayland bahtı", "Thai baht", "฿"),
        new("EGP", "Mısır lirası", "Egyptian pound", "E£"),
    ];

    private static readonly Dictionary<string, string> Aliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["tl"] = "TRY", ["₺"] = "TRY", ["lira"] = "TRY", ["türk lirası"] = "TRY", ["turk lirasi"] = "TRY", ["ytl"] = "TRY",
        ["$"] = "USD", ["dolar"] = "USD", ["dollar"] = "USD", ["dollars"] = "USD", ["dolları"] = "USD", ["us$"] = "USD",
        ["€"] = "EUR", ["euro"] = "EUR", ["avro"] = "EUR", ["euros"] = "EUR",
        ["£"] = "GBP", ["sterlin"] = "GBP", ["pound"] = "GBP", ["pounds"] = "GBP", ["sterling"] = "GBP",
        ["¥"] = "JPY", ["yen"] = "JPY", ["frank"] = "CHF", ["franc"] = "CHF", ["frang"] = "CHF",
        ["ruble"] = "RUB", ["rublesi"] = "RUB", ["₽"] = "RUB", ["yuan"] = "CNY", ["rmb"] = "CNY",
        ["riyal"] = "SAR", ["dirhem"] = "AED", ["dirham"] = "AED", ["manat"] = "AZN", ["lari"] = "GEL",
        ["rupi"] = "INR", ["rupee"] = "INR", ["₹"] = "INR", ["won"] = "KRW", ["₩"] = "KRW", ["real"] = "BRL",
        ["zloti"] = "PLN", ["forint"] = "HUF", ["grivna"] = "UAH", ["₴"] = "UAH", ["şekel"] = "ILS", ["shekel"] = "ILS",
        ["baht"] = "THB", ["rand"] = "ZAR",
    };

    private static readonly Dictionary<string, CurrencyInfo> ByCode = All.ToDictionary(c => c.Code, StringComparer.OrdinalIgnoreCase);

    public static CurrencyInfo? Find(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var t = text.Trim();
        if (ByCode.TryGetValue(t, out var c)) return c;
        if (Aliases.TryGetValue(t, out var code)) return ByCode[code];
        return null;
    }

    public static CurrencyInfo? ByIsoCode(string code) => ByCode.GetValueOrDefault(code);
}
