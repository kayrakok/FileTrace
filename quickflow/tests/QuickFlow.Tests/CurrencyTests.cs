using QuickFlow.Core.Commands;
using QuickFlow.Core.Commands.Providers;
using QuickFlow.Core.Currency;
using QuickFlow.Core.Localization;
using System.Net;
using System.Text;

namespace QuickFlow.Tests;

public class CurrencyTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);

    private sealed class MemoryCache : IRateCache
    {
        public RateSnapshot? Stored;
        public int Saves;
        public RateSnapshot? Load() => Stored;
        public void Save(RateSnapshot snapshot) { Stored = snapshot; Saves++; }
    }

    private sealed class FakeSource(Func<RateSnapshot> fetch, string name = "Fake") : IRateSource
    {
        public int Calls;
        public string Name => name;
        public Task<RateSnapshot> FetchAsync(CancellationToken ct) { Calls++; return Task.FromResult(fetch()); }
    }

    private static RateSnapshot Snap(DateTimeOffset fetched, string source = "Fake") => new("EUR",
        new Dictionary<string, decimal> { ["USD"] = 1.05m, ["TRY"] = 36.75m, ["GBP"] = 0.83m },
        DateOnly.FromDateTime(fetched.UtcDateTime), fetched, source);

    [Fact]
    public void ConvertsThroughBase()
    {
        var s = Snap(T0);
        Assert.Equal(35m, s.Convert(1, "USD", "TRY"));
        Assert.Equal(1.05m, s.Convert(1, "EUR", "USD"));
        Assert.Equal(100m, Math.Round(s.Convert(s.Convert(100, "TRY", "GBP"), "GBP", "TRY"), 10));
    }

    [Fact]
    public async Task FreshFetchIsCurrentThenBecomesStale()
    {
        var time = new FakeTime(T0);
        var cache = new MemoryCache();
        var svc = new CurrencyService([new FakeSource(() => Snap(time.GetUtcNow()))], cache, time);
        Assert.Equal(RateFreshness.Unavailable, svc.Status.Freshness);
        Assert.True(await svc.RefreshAsync());
        Assert.Equal(RateFreshness.Current, svc.Status.Freshness);
        Assert.Equal(1, cache.Saves);
        time.Advance(TimeSpan.FromHours(13));
        Assert.Equal(RateFreshness.Stale, svc.Status.Freshness);
    }

    [Fact]
    public async Task OfflineKeepsLastKnownRatesMarkedStale()
    {
        var time = new FakeTime(T0);
        var cache = new MemoryCache { Stored = Snap(T0 - TimeSpan.FromDays(3)) };
        var failing = new FakeSource(() => throw new HttpRequestException("offline"));
        var svc = new CurrencyService([failing], cache, time);
        Assert.False(await svc.RefreshAsync());
        var st = svc.Status;
        Assert.Equal(RateFreshness.Stale, st.Freshness); // never shown as current
        Assert.NotNull(st.Snapshot);
        Assert.Contains("HttpRequestException", st.LastError);
        Assert.True(svc.TryConvert(10, "USD", "TRY", out var v, out _));
        Assert.Equal(350m, v);
        // Back-off: no new attempt right away.
        Assert.False(svc.NeedsRefresh);
        time.Advance(TimeSpan.FromMinutes(6));
        Assert.True(svc.NeedsRefresh);
    }

    [Fact]
    public async Task FallsBackToSecondSource()
    {
        var time = new FakeTime(T0);
        var first = new FakeSource(() => throw new TaskCanceledException("timeout"), "A");
        var second = new FakeSource(() => Snap(time.GetUtcNow(), "B"), "B");
        var svc = new CurrencyService([first, second], new MemoryCache(), time);
        Assert.True(await svc.RefreshAsync());
        Assert.Equal("B", svc.Status.Snapshot!.Source);
        Assert.Equal(1, first.Calls);
    }

    [Fact]
    public async Task RejectsSnapshotsWithoutMajorCurrencies()
    {
        var svc = new CurrencyService([new FakeSource(() => new RateSnapshot("EUR", new Dictionary<string, decimal> { ["JPY"] = 160m }, new DateOnly(2026, 1, 1), T0, "X"))], new MemoryCache(), new FakeTime(T0));
        Assert.False(await svc.RefreshAsync());
        Assert.Equal(RateFreshness.Unavailable, svc.Status.Freshness);
    }

    [Fact]
    public async Task OnlineDisabledNeverFetches()
    {
        var src = new FakeSource(() => Snap(T0));
        var svc = new CurrencyService([src], new MemoryCache(), new FakeTime(T0)) { OnlineEnabled = false };
        Assert.False(await svc.RefreshAsync(force: true));
        Assert.Equal(0, src.Calls);
    }

    private sealed class StubHandler(HttpStatusCode code, string body) : HttpMessageHandler
    {
        public Uri? LastUri;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            LastUri = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(code) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }

    [Fact]
    public async Task ParsesFrankfurterResponse()
    {
        var h = new StubHandler(HttpStatusCode.OK, """{"amount":1.0,"base":"EUR","date":"2026-12-07","rates":{"USD":1.0512,"TRY":36.812,"GBP":0.8321,"bad":"x"}}""");
        var src = new FrankfurterRateSource(new HttpClient(h), new FakeTime(T0));
        var s = await src.FetchAsync(default);
        Assert.Equal("EUR", s.BaseCurrency);
        Assert.Equal(new DateOnly(2026, 12, 7), s.RateDate);
        Assert.Equal(36.812m, s.Rates["TRY"]);
        Assert.Equal(3, s.Rates.Count);
        Assert.Equal(T0, s.FetchedAt);
        // Only the base currency is sent: no user data in the request.
        Assert.Equal("api.frankfurter.dev", h.LastUri!.Host);
        Assert.Equal("?base=EUR", h.LastUri.Query);
    }

    [Fact]
    public async Task ParsesOpenErApiResponse()
    {
        var h = new StubHandler(HttpStatusCode.OK, """{"result":"success","base_code":"USD","time_last_update_unix":1796601600,"rates":{"USD":1,"TRY":35.1,"EUR":0.95}}""");
        var s = await new OpenErApiRateSource(new HttpClient(h), new FakeTime(T0)).FetchAsync(default);
        Assert.Equal("USD", s.BaseCurrency);
        Assert.False(s.Rates.ContainsKey("USD"));
        Assert.Equal(35.1m, s.Convert(1, "USD", "TRY"));
    }

    [Fact]
    public async Task HttpErrorsAndGarbageAreHandled()
    {
        var svc = new CurrencyService(
        [
            new FrankfurterRateSource(new HttpClient(new StubHandler(HttpStatusCode.ServiceUnavailable, "down"))),
            new OpenErApiRateSource(new HttpClient(new StubHandler(HttpStatusCode.OK, "<html>not json</html>"))),
        ], new MemoryCache(), new FakeTime(T0));
        Assert.False(await svc.RefreshAsync());
        Assert.Equal(RateFreshness.Unavailable, svc.Status.Freshness);
        Assert.NotNull(svc.Status.LastError);
    }

    [Theory]
    [InlineData("100 usd try", "USD", "TRY")]
    [InlineData("100 USD to EUR", "USD", "EUR")]
    [InlineData("100 dolar kaç tl", "USD", "TRY")]
    [InlineData("50 € $", "EUR", "USD")]
    [InlineData("$20 to try", "USD", "TRY")]
    [InlineData("1,5 sterlin tl", "GBP", "TRY")]
    public void ProviderParsesQueries(string q, string from, string to)
    {
        var svc = new CurrencyService([], new MemoryCache { Stored = Snap(DateTimeOffset.UtcNow) }) { OnlineEnabled = false };
        var p = new CurrencyProvider(svc);
        var results = p.Query(new QueryContext(q, AppLanguage.English, DateTimeOffset.UtcNow)).ToList();
        var r = Assert.Single(results);
        Assert.EndsWith(" " + to, r.Title);
        Assert.Contains($"{from} → {to}", r.Subtitle);
        Assert.Null(r.Warning);
    }

    [Fact]
    public void StaleRatesCarryAWarning()
    {
        var svc = new CurrencyService([], new MemoryCache { Stored = Snap(DateTimeOffset.UtcNow.AddDays(-2)) }) { OnlineEnabled = false };
        var r = new CurrencyProvider(svc).Query(new QueryContext("100 usd try", AppLanguage.Turkish, DateTimeOffset.UtcNow)).Single();
        Assert.NotNull(r.Warning);
        Assert.Contains("Son bilinen", r.Subtitle);
    }

    [Fact]
    public void NoRatesExplainsInsteadOfGuessing()
    {
        var svc = new CurrencyService([], new MemoryCache()) { OnlineEnabled = false };
        var r = new CurrencyProvider(svc).Query(new QueryContext("100 usd try", AppLanguage.English, DateTimeOffset.UtcNow)).Single();
        Assert.Equal(L.T("currency.unavailable", AppLanguage.English), r.Title);
    }

    [Theory]
    [InlineData("10 km mile")]
    [InlineData("hello world")]
    [InlineData("usd")]
    [InlineData("app chrome")]
    public void ProviderIgnoresOtherQueries(string q)
    {
        var svc = new CurrencyService([], new MemoryCache { Stored = Snap(DateTimeOffset.UtcNow) }) { OnlineEnabled = false };
        Assert.Empty(new CurrencyProvider(svc).Query(new QueryContext(q, AppLanguage.English, DateTimeOffset.UtcNow)));
    }
}
