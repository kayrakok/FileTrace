using System.Diagnostics;

namespace QuickFlow.Core.Commands;

/// <summary>Usage statistics used to rank results the user picks often and recently.</summary>
public interface IUsageRanking
{
    /// <summary>Returns a 0..1 boost for the key.</summary>
    double GetBoost(string usageKey);
}

public sealed class CommandEngine
{
    private readonly IReadOnlyList<ICommandProvider> _providers;
    private readonly IUsageRanking? _usage;
    private readonly Action<string, Exception>? _onProviderError;

    public CommandEngine(IEnumerable<ICommandProvider> providers, IUsageRanking? usage = null, Action<string, Exception>? onProviderError = null)
    {
        _providers = providers.ToList();
        _usage = usage;
        _onProviderError = onProviderError;
    }

    public IReadOnlyList<ICommandProvider> Providers => _providers;

    /// <summary>Last query's per-provider timings in milliseconds (diagnostics).</summary>
    public IReadOnlyDictionary<string, double> LastTimings { get; private set; } = new Dictionary<string, double>();

    public IReadOnlyList<SearchResult> Search(QueryContext context, int maxResults = 30)
    {
        var all = new List<SearchResult>();
        var timings = new Dictionary<string, double>();
        foreach (var p in _providers)
        {
            if (context.Cancellation.IsCancellationRequested) break;
            var sw = Stopwatch.StartNew();
            try
            {
                foreach (var r in p.Query(context))
                {
                    if (r.UsageKey is { } key && _usage is not null)
                    {
                        var boost = _usage.GetBoost(key);
                        // Learned picks rise, but never above exact computed answers (calculations etc. score ~900+).
                        r.Score = Math.Min(890, r.Score + boost * 250);
                    }
                    all.Add(r);
                }
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                // One broken provider must never break the launcher.
                _onProviderError?.Invoke(p.Id, ex);
            }
            timings[p.Id] = sw.Elapsed.TotalMilliseconds;
        }
        LastTimings = timings;

        // Stable sort: score desc, then provider order.
        var ordered = all
            .Select((r, i) => (r, i))
            .OrderByDescending(x => x.r.Score)
            .ThenBy(x => x.i)
            .Select(x => x.r);

        // Remove duplicates (same usage key), keeping the best.
        var seen = new HashSet<string>();
        var result = new List<SearchResult>();
        foreach (var r in ordered)
        {
            if (r.UsageKey is { } k && !seen.Add(k)) continue;
            result.Add(r);
            if (result.Count >= maxResults) break;
        }
        return result;
    }
}
