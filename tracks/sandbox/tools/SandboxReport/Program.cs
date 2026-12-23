// SandboxReport: reads the console log of a `bytex run` sandbox node and writes a Markdown report:
// requirement checks, run summary, heartbeat table, every order and fill, the simulated account,
// and (with --fetch or --klines) a check of every fill and every order against the venue's own
// public one-minute candles, including the EMA crossover rebuilt from those candles.
//
// It only reads the log and, with --fetch, Bybit's public kline endpoint. It needs no key.
//
// dotnet run -- --log run\bybit-run.log --date 2026-12-24 --fetch --out run\report.md --trim run\bybit-run.trimmed.log

using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

var inv = CultureInfo.InvariantCulture;
var opts = ParseArgs(args);
if (!opts.TryGetValue("log", out var logPath) || !opts.TryGetValue("date", out var dateText))
{
    Console.Error.WriteLine("usage: SandboxReport --log <file> --date <yyyy-MM-dd, UTC date of the first line> [--venue BYBIT] [--symbol BTCUSDT] [--category spot] [--fetch | --klines <file.json>] [--save-klines <file.json>] [--out <report.md>] [--trim <file>] [--trim-budget 42000] [--exit-code N] [--fast 5] [--slow 13] [--start-usdt 100000] [--start-btc 1]");
    return 2;
}

string venue = opts.GetValueOrDefault("venue", "BYBIT");
string symbol = opts.GetValueOrDefault("symbol", "BTCUSDT");
string category = opts.GetValueOrDefault("category", "spot");
int fastP = int.Parse(opts.GetValueOrDefault("fast", "5"), inv);
int slowP = int.Parse(opts.GetValueOrDefault("slow", "13"), inv);
DateTime day0 = DateTime.SpecifyKind(DateTime.ParseExact(dateText, "yyyy-MM-dd", inv), DateTimeKind.Utc);

// ---------- parse ----------
var lineRx = new Regex(@"^(?<t>\d{2}:\d{2}:\d{2}\.\d{3}) (?<lvl>trce|dbug|info|warn|fail|crit): (?<cat>[^\[]+)\[\d+\] ?(?<msg>.*)$");
var hbRx = new Regex(@"Heartbeat: queue (?<pend>\d+) pending / (?<proc>\d+) processed, orders open (?<oo>\d+), positions open (?<po>\d+), data (?<data>\d+), events (?<ev>\d+)");
var fillRx = new Regex(@"OrderFilled\((?<id>[^,]+), (?<side>Buy|Sell) (?<qty>[0-9.]+) @ (?<px>[0-9.]+), commission=(?<fee>[0-9.]+) (?<feeCcy>[A-Z0-9]+), (?<liq>\w+)\)");
var orderRx = new Regex(@"Order(?<kind>Submitted|Accepted|Rejected|Denied|Canceled|Cancelled|Expired)\((?<id>[^,)]+)");

string[] raw = File.ReadAllLines(logPath);
var lines = new List<LogLine>();
DateTime? prev = null;
int dayOffset = 0;
foreach (string text in raw)
{
    var m = lineRx.Match(text);
    if (!m.Success) { lines.Add(new LogLine(text, null, "", "", text)); continue; }
    var tod = TimeSpan.ParseExact(m.Groups["t"].Value, @"hh\:mm\:ss\.fff", inv);
    var ts = day0.AddDays(dayOffset) + tod;
    if (prev is { } p && ts < p - TimeSpan.FromHours(1)) { dayOffset++; ts = ts.AddDays(1); }
    prev = ts;
    lines.Add(new LogLine(text, ts, m.Groups["lvl"].Value, m.Groups["cat"].Value.Trim(), m.Groups["msg"].Value));
}

var stamped = lines.Where(l => l.Ts is not null).ToList();
if (stamped.Count == 0) { Console.Error.WriteLine("no log lines with a timestamp found"); return 1; }
DateTime first = stamped[0].Ts!.Value, last = stamped[^1].Ts!.Value;
DateTime? running = stamped.FirstOrDefault(l => l.Msg.Contains("running with", StringComparison.Ordinal))?.Ts;
DateTime? stopping = stamped.FirstOrDefault(l => l.Msg.StartsWith("Stopping trading node", StringComparison.Ordinal))?.Ts;
bool stopped = stamped.Any(l => Regex.IsMatch(l.Msg, @"^Trading node \S+ stopped"));

var hbs = new List<Heartbeat>();
foreach (var l in stamped)
{
    var m = hbRx.Match(l.Msg);
    if (m.Success)
    {
        hbs.Add(new Heartbeat(l.Ts!.Value, long.Parse(m.Groups["proc"].Value, inv), long.Parse(m.Groups["data"].Value, inv),
            int.Parse(m.Groups["oo"].Value, inv), int.Parse(m.Groups["po"].Value, inv), long.Parse(m.Groups["ev"].Value, inv), long.Parse(m.Groups["pend"].Value, inv)));
    }
}

var fills = new List<Fill>();
var orderEvents = new Dictionary<string, List<string>>(StringComparer.Ordinal);
var submitted = new Dictionary<string, DateTime>(StringComparer.Ordinal);
foreach (var l in stamped)
{
    var fm = fillRx.Match(l.Msg);
    if (fm.Success)
    {
        fills.Add(new Fill(l.Ts!.Value, fm.Groups["id"].Value, fm.Groups["side"].Value, decimal.Parse(fm.Groups["qty"].Value, inv),
            decimal.Parse(fm.Groups["px"].Value, inv), decimal.Parse(fm.Groups["fee"].Value, inv), fm.Groups["feeCcy"].Value, fm.Groups["liq"].Value));
        Add(orderEvents, fm.Groups["id"].Value, "Filled");
        continue;
    }
    var om = orderRx.Match(l.Msg);
    if (om.Success && l.Cat.EndsWith("OrderCoordinator", StringComparison.Ordinal))
    {
        Add(orderEvents, om.Groups["id"].Value, om.Groups["kind"].Value);
        if (om.Groups["kind"].Value == "Submitted") { submitted.TryAdd(om.Groups["id"].Value, l.Ts!.Value); }
    }
}

int warn = stamped.Count(l => l.Lvl == "warn"), fail = stamped.Count(l => l.Lvl is "fail" or "crit");
var disconnects = stamped.Where(l => l.Msg.Contains("disconnected", StringComparison.OrdinalIgnoreCase) && l.Lvl == "warn").ToList();
var reconnecting = stamped.Where(l => l.Msg.StartsWith("Reconnecting", StringComparison.Ordinal)).ToList();
var wsConnected = stamped.Where(l => l.Msg.StartsWith("WebSocket connected", StringComparison.Ordinal)).ToList();
int unparsed = lines.Count(l => l.Ts is null && !string.IsNullOrWhiteSpace(l.Text));

// ---------- simulated account ----------
decimal usdt = decimal.Parse(opts.GetValueOrDefault("start-usdt", "100000"), inv);
decimal btc = decimal.Parse(opts.GetValueOrDefault("start-btc", "1"), inv);
decimal usdt0 = usdt, btc0 = btc, feesUsdt = 0, feesBtc = 0;
foreach (var f in fills)
{
    if (f.Side == "Buy") { usdt -= f.Qty * f.Px; btc += f.Qty; } else { usdt += f.Qty * f.Px; btc -= f.Qty; }
    if (f.FeeCcy == "USDT") { usdt -= f.Fee; feesUsdt += f.Fee; } else if (f.FeeCcy == "BTC") { btc -= f.Fee; feesBtc += f.Fee; }
}
// Round trips: a buy and the sell that follows it, in fill order (the strategy is long-or-flat).
var trips = new List<(Fill Buy, Fill Sell)>();
Fill? open = null;
foreach (var f in fills)
{
    if (f.Side == "Buy" && open is null) { open = f; }
    else if (f.Side == "Sell" && open is not null) { trips.Add((open, f)); open = null; }
}

// ---------- requirement checks ----------
var checks = new List<(string What, bool Ok, string Evidence)>();
void Check(string what, Func<LogLine, bool> pred)
{
    var hit = stamped.FirstOrDefault(pred);
    checks.Add((what, hit is not null, hit is null ? "not found" : $"`{Short(hit.Text)}`"));
}
Check($"Data client {venue} registered", l => l.Msg == $"Registered data client {venue}");
Check($"{venue} public socket connected", l => l.Msg.StartsWith("WebSocket connected to wss://", StringComparison.Ordinal));
Check($"Sandbox is the execution client for {venue}", l => l.Msg.StartsWith("Registered execution client", StringComparison.Ordinal) && l.Msg.EndsWith($"for {venue}", StringComparison.Ordinal));
Check("Node runs in the Sandbox environment", l => l.Msg.Contains("(Sandbox)", StringComparison.Ordinal) && l.Msg.StartsWith("Starting trading node", StringComparison.Ordinal));
Check($"Market bx-market:v2/{venue}/{symbol} matched by the paper venue", l => l.Msg.Contains($"bx-market:v2/{venue}/{symbol}", StringComparison.Ordinal));
Check("Simulated cash account opened with 100000 USDT and 1 BTC", l => l.Msg.Contains("Initialized account CashAccount", StringComparison.Ordinal) && l.Msg.Contains("100000.", StringComparison.Ordinal) && l.Msg.Contains("1.00000000 BTC", StringComparison.Ordinal));
checks.Add(("Heartbeats with a positive data count", hbs.Any(h => h.Data > 0), $"{hbs.Count(h => h.Data > 0)} of {hbs.Count}"));
bool monotonic = hbs.Zip(hbs.Skip(1)).All(z => z.Second.Data >= z.First.Data);
checks.Add(("Data count never goes backwards", monotonic && hbs.Count > 1, monotonic ? "yes" : "NO"));
checks.Add(("At least one simulated fill", fills.Count > 0, $"{fills.Count} fills"));
checks.Add(("Node stopped cleanly", stopped, stopped ? "`Trading node ... stopped` present" : "no stop line"));
checks.Add(("No fail/crit lines", fail == 0, $"{fail}"));
if (opts.TryGetValue("exit-code", out var ec)) { checks.Add(("Process exit code 0", ec == "0", ec)); }

// ---------- venue candles ----------
var klines = new SortedDictionary<DateTime, Kline>();
string? klineNote = null;
if (opts.ContainsKey("fetch") || opts.ContainsKey("klines"))
{
    try
    {
        var docs = new List<string>();
        if (opts.TryGetValue("klines", out var kf)) { docs.Add(File.ReadAllText(kf)); }
        else
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            var from = Floor(first).AddMinutes(-1);
            var to = Floor(last).AddMinutes(1);
            for (var s = from; s <= to; s = s.AddMinutes(1000))
            {
                var e = s.AddMinutes(999) < to ? s.AddMinutes(999) : to;
                string url = $"https://api.bybit.com/v5/market/kline?category={category}&symbol={symbol}&interval=1&start={Ms(s)}&end={Ms(e)}&limit=1000";
                docs.Add(await http.GetStringAsync(url));
            }
            if (opts.TryGetValue("save-klines", out var save)) { await File.WriteAllTextAsync(save, "[" + string.Join(",", docs) + "]"); }
        }
        foreach (var d in docs)
        {
            using var jd = JsonDocument.Parse(d);
            IEnumerable<JsonElement> roots = jd.RootElement.ValueKind == JsonValueKind.Array ? jd.RootElement.EnumerateArray().ToList() : new List<JsonElement> { jd.RootElement };
            foreach (var root in roots)
            {
                if (root.GetProperty("retCode").GetInt32() != 0) { throw new InvalidOperationException("Bybit answered " + root.GetProperty("retMsg").GetString()); }
                foreach (var row in root.GetProperty("result").GetProperty("list").EnumerateArray())
                {
                    var start = DateTimeOffset.FromUnixTimeMilliseconds(long.Parse(row[0].GetString()!, inv)).UtcDateTime;
                    klines[start] = new Kline(start, D(row[1]), D(row[2]), D(row[3]), D(row[4]));
                }
            }
        }
    }
    catch (Exception e) { klineNote = $"Venue candles not available: {e.GetType().Name}: {e.Message}"; klines.Clear(); }
}

// EMA crossover rebuilt from the venue's candles, the way EmaCross trades on the node's computed bars.
var predicted = new List<(DateTime At, string Side)>();
if (klines.Count > 0 && running is { } runAt)
{
    var fast = new Ema(fastP); var slow = new Ema(slowP);
    bool longPos = false;
    var startMinute = Floor(runAt);
    DateTime endAt = stopping ?? last;
    foreach (var k in klines.Values.Where(k => k.Start >= startMinute))
    {
        var close = k.Start.AddMinutes(1);
        if (close > endAt) { break; }
        fast.Update(k.Close); slow.Update(k.Close);
        if (!fast.Ready || !slow.Ready) { continue; }
        if (fast.Value > slow.Value && !longPos) { predicted.Add((close, "Buy")); longPos = true; }
        else if (fast.Value < slow.Value && longPos) { predicted.Add((close, "Sell")); longPos = false; }
    }
}

// ---------- write report ----------
var sb = new StringBuilder();
TimeSpan span = last - first;
sb.AppendLine($"### Run summary ({venue} {symbol} {category}, sandbox execution)");
sb.AppendLine();
sb.AppendLine("| | |");
sb.AppendLine("|---|---|");
sb.AppendLine($"| First log line (UTC) | {first:yyyy-MM-dd HH:mm:ss.fff} |");
sb.AppendLine($"| Node running (UTC) | {(running is { } r0 ? r0.ToString("HH:mm:ss.fff", inv) : "n/a")} |");
sb.AppendLine($"| Stop requested (UTC) | {(stopping is { } s0 ? s0.ToString("HH:mm:ss.fff", inv) : "n/a")} |");
sb.AppendLine($"| Last log line (UTC) | {last:yyyy-MM-dd HH:mm:ss.fff} |");
sb.AppendLine($"| Length | {(int)span.TotalHours}h {span.Minutes:00}m {span.Seconds:00}s |");
sb.AppendLine($"| Log lines | {lines.Count} ({unparsed} without a timestamp) |");
sb.AppendLine($"| Heartbeats | {hbs.Count}, {hbs.Count(h => h.Data > 0)} with a positive data count |");
if (hbs.Count > 0)
{
    sb.AppendLine($"| Data messages at last heartbeat | {hbs[^1].Data.ToString("N0", inv)} |");
    var rateSpan = (hbs[^1].At - hbs[0].At).TotalSeconds;
    if (rateSpan > 0) { sb.AppendLine($"| Average data rate | {((hbs[^1].Data - hbs[0].Data) / rateSpan).ToString("0.0", inv)} messages/s |"); }
    var gaps = hbs.Zip(hbs.Skip(1)).Select(z => z.Second.At - z.First.At).DefaultIfEmpty(TimeSpan.Zero).Max();
    sb.AppendLine($"| Longest gap between heartbeats | {gaps.TotalSeconds.ToString("0.0", inv)} s |");
    sb.AppendLine($"| Largest pending queue at a heartbeat | {hbs.Max(h => h.Pending)} |");
}
sb.AppendLine($"| Orders submitted | {submitted.Count} |");
sb.AppendLine($"| Orders filled | {orderEvents.Count(o => o.Value.Contains("Filled"))} |");
sb.AppendLine($"| Orders rejected / denied | {orderEvents.Count(o => o.Value.Any(v => v is "Rejected" or "Denied"))} |");
sb.AppendLine($"| Fills | {fills.Count} ({fills.Count(f => f.Side == "Buy")} buy, {fills.Count(f => f.Side == "Sell")} sell) |");
sb.AppendLine($"| Complete round trips | {trips.Count}{(open is not null ? " (one position still open at the end)" : "")} |");
sb.AppendLine($"| Socket disconnects / reconnect attempts / connects | {disconnects.Count} / {reconnecting.Count} / {wsConnected.Count} |");
sb.AppendLine($"| warn / fail lines | {warn} / {fail} |");
sb.AppendLine($"| Clean stop | {(stopped ? "yes" : "no")}{(opts.TryGetValue("exit-code", out var ec2) ? $", exit code {ec2}" : "")} |");
sb.AppendLine();

sb.AppendLine("### Issue requirements, checked against the log");
sb.AppendLine();
sb.AppendLine("| Requirement | Met | Evidence |");
sb.AppendLine("|---|---|---|");
foreach (var c in checks) { sb.AppendLine($"| {c.What} | {(c.Ok ? "yes" : "**NO**")} | {c.Evidence} |"); }
sb.AppendLine();

if (hbs.Count > 0)
{
    sb.AppendLine("### Heartbeats (every 15 minutes, and the last)");
    sb.AppendLine();
    sb.AppendLine("| UTC | Data | Since previous row | Rate/s | Orders open | Positions open | Events |");
    sb.AppendLine("|---|---:|---:|---:|---:|---:|---:|");
    Heartbeat? prevRow = null;
    var rows = hbs.Where((h, i) => i == 0 || i == hbs.Count - 1 || (h.At - hbs[0].At).TotalMinutes % 15 < 1).ToList();
    foreach (var h in rows.Distinct())
    {
        string delta = prevRow is null ? "" : (h.Data - prevRow.Data).ToString("N0", inv);
        string rate = prevRow is null ? "" : ((h.Data - prevRow.Data) / Math.Max(1, (h.At - prevRow.At).TotalSeconds)).ToString("0.0", inv);
        sb.AppendLine($"| {h.At:HH:mm:ss} | {h.Data.ToString("N0", inv)} | {delta} | {rate} | {h.OrdersOpen} | {h.PositionsOpen} | {h.Events} |");
        prevRow = h;
    }
    sb.AppendLine();
}

if (fills.Count > 0)
{
    sb.AppendLine("### Fills" + (klines.Count > 0 ? $", checked against {venue}'s own public 1-minute candles" : ""));
    sb.AppendLine();
    sb.AppendLine(klines.Count > 0
        ? "| UTC | Side | Qty | Price | Fee | Liquidity | Venue candle that minute (low - high) | Inside | Previous minute close |"
        : "| UTC | Side | Qty | Price | Fee | Liquidity |");
    sb.AppendLine(klines.Count > 0 ? "|---|---|---:|---:|---:|---|---|---|---:|" : "|---|---|---:|---:|---:|---|");
    int inside = 0;
    foreach (var f in fills)
    {
        string row = $"| {f.At:HH:mm:ss.fff} | {f.Side} | {f.Qty.ToString(inv)} | {f.Px.ToString(inv)} | {f.Fee.ToString(inv)} {f.FeeCcy} | {f.Liq} |";
        if (klines.Count > 0)
        {
            klines.TryGetValue(Floor(f.At), out var k);
            klines.TryGetValue(Floor(f.At).AddMinutes(-1), out var kp);
            if (k is null) { row += " n/a | n/a |"; }
            else
            {
                bool ok = f.Px >= k.Low && f.Px <= k.High;
                if (ok) { inside++; }
                decimal off = f.Px < k.Low ? f.Px - k.Low : f.Px > k.High ? f.Px - k.High : 0;
                row += $" {k.Low.ToString(inv)} - {k.High.ToString(inv)} | {(ok ? "yes" : $"no ({off.ToString("+0.##;-0.##", inv)})")} |";
            }
            row += $" {(kp is null ? "n/a" : kp.Close.ToString(inv))} |";
        }
        sb.AppendLine(row);
    }
    sb.AppendLine();
    if (klines.Count > 0) { sb.AppendLine($"{inside} of {fills.Count} fill prices lie inside {venue}'s own traded range for that minute."); sb.AppendLine(); }
}

if (predicted.Count > 0 || (klines.Count > 0 && submitted.Count > 0))
{
    var actual = submitted.OrderBy(s => s.Value).Select(s => s.Value).ToList();
    var actualMinutes = actual.Select(Floor).ToHashSet();
    var predMinutes = predicted.Select(p => p.At).ToHashSet();
    int matched = predicted.Count(p => actualMinutes.Contains(p.At));
    var stopMinute = stopping is { } st ? Floor(st) : (DateTime?)null;
    var unexplained = actual.Where(a => !predMinutes.Contains(Floor(a)) && !(stopMinute is { } sm && Floor(a) >= sm)).ToList();
    sb.AppendLine($"### EMA {fastP}/{slowP} crossover rebuilt from {venue}'s own candles");
    sb.AppendLine();
    sb.AppendLine($"Closes of {venue}'s public 1-minute candles from the minute the node started, fed through EMA {fastP} and EMA {slowP} the way `EmaCross` does (an EMA seeds on its first close; both must be initialised; buy when flat and fast > slow, close when long and fast < slow).");
    sb.AppendLine();
    sb.AppendLine($"- Orders the rebuild calls for: {predicted.Count}; the node sent {matched} of them in the same minute.");
    sb.AppendLine($"- Node orders the rebuild does not call for (stop-time close excluded): {unexplained.Count}{(unexplained.Count > 0 ? " at " + string.Join(", ", unexplained.Select(u => u.ToString("HH:mm:ss", inv))) : "")}.");
    var missed = predicted.Where(p => !actualMinutes.Contains(p.At)).ToList();
    sb.AppendLine($"- Rebuild orders the node did not send: {missed.Count}{(missed.Count > 0 ? " at " + string.Join(", ", missed.Select(u => u.At.ToString("HH:mm", inv) + " " + u.Side)) : "")}.");
    sb.AppendLine();
    sb.AppendLine("The node builds its bars from the trades it received, closed by its own clock, so a lost connection or a clock offset can move a crossover by a minute; this table is a check, not a proof.");
    sb.AppendLine();
}
if (klineNote is not null) { sb.AppendLine($"_{klineNote}_"); sb.AppendLine(); }

sb.AppendLine("### Simulated account (from the fills in the log)");
sb.AppendLine();
sb.AppendLine("| | USDT | BTC |");
sb.AppendLine("|---|---:|---:|");
sb.AppendLine($"| Start | {usdt0.ToString("0.00000000", inv)} | {btc0.ToString("0.00000000", inv)} |");
sb.AppendLine($"| Fees paid | {feesUsdt.ToString("0.00000000", inv)} | {feesBtc.ToString("0.00000000", inv)} |");
sb.AppendLine($"| End | {usdt.ToString("0.00000000", inv)} | {btc.ToString("0.00000000", inv)} |");
sb.AppendLine($"| Change | {(usdt - usdt0).ToString("+0.00000000;-0.00000000", inv)} | {(btc - btc0).ToString("+0.00000000;-0.00000000;0", inv)} |");
sb.AppendLine();
if (trips.Count > 0)
{
    sb.AppendLine("| Round trip | Buy (UTC) | Buy price | Sell (UTC) | Sell price | Gross USDT | Fees USDT | Net USDT |");
    sb.AppendLine("|---:|---|---:|---|---:|---:|---:|---:|");
    int i = 1;
    foreach (var (b, s) in trips)
    {
        decimal gross = (s.Px - b.Px) * b.Qty;
        decimal fee = (b.FeeCcy == "USDT" ? b.Fee : b.Fee * b.Px) + (s.FeeCcy == "USDT" ? s.Fee : s.Fee * s.Px);
        sb.AppendLine($"| {i++} | {b.At:HH:mm:ss} | {b.Px.ToString(inv)} | {s.At:HH:mm:ss} | {s.Px.ToString(inv)} | {gross.ToString("+0.0000;-0.0000", inv)} | {fee.ToString("0.0000", inv)} | {(gross - fee).ToString("+0.0000;-0.0000", inv)} |");
    }
    sb.AppendLine();
}
if (disconnects.Count + reconnecting.Count > 0)
{
    sb.AppendLine("### Connection events");
    sb.AppendLine();
    foreach (var l in stamped.Where(l => disconnects.Contains(l) || reconnecting.Contains(l) || (wsConnected.Contains(l) && l != wsConnected[0]))) { sb.AppendLine($"- `{Short(l.Text)}`"); }
    sb.AppendLine();
}

string report = sb.ToString();
if (opts.TryGetValue("out", out var outPath)) { File.WriteAllText(outPath, report); Console.WriteLine($"report: {outPath} ({report.Length} chars)"); }
else { Console.WriteLine(report); }

// ---------- trimmed log for the PR body ----------
if (opts.TryGetValue("trim", out var trimPath))
{
    int budget = int.Parse(opts.GetValueOrDefault("trim-budget", "42000"), inv);
    int total = raw.Sum(l => l.Length + 1);
    List<string> kept;
    string note;
    if (total <= budget) { kept = raw.ToList(); note = "complete log, nothing removed"; }
    else
    {
        // Keep every line that is not a heartbeat; keep heartbeats at a stride that fits, plus the first ten and the last five.
        var hbIdx = raw.Select((l, i) => (l, i)).Where(x => x.l.Contains("Heartbeat:", StringComparison.Ordinal)).Select(x => x.i).ToList();
        int other = total - hbIdx.Sum(i => raw[i].Length + 1);
        int avg = hbIdx.Count == 0 ? 1 : hbIdx.Sum(i => raw[i].Length + 1) / hbIdx.Count;
        int room = Math.Max(15, (budget - other) / Math.Max(1, avg));
        int stride = Math.Max(1, (int)Math.Ceiling(hbIdx.Count / (double)room));
        var keepHb = new HashSet<int>(hbIdx.Where((idx, n) => n < 10 || n >= hbIdx.Count - 5 || n % stride == 0));
        kept = raw.Where((l, i) => !l.Contains("Heartbeat:", StringComparison.Ordinal) || keepHb.Contains(i)).ToList();
        note = $"every line kept except heartbeats: {keepHb.Count} of {hbIdx.Count} heartbeats shown (the first 10, one in every {stride}, the last 5); the full log has {raw.Length} lines";
    }
    File.WriteAllLines(trimPath, kept);
    Console.WriteLine($"trimmed log: {trimPath} ({kept.Sum(l => l.Length + 1)} chars, {kept.Count} lines; {note})");
}
return checks.All(c => c.Ok) ? 0 : 3;

// ---------- helpers ----------
static Dictionary<string, string> ParseArgs(string[] a)
{
    var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    for (int i = 0; i < a.Length; i++)
    {
        if (!a[i].StartsWith("--", StringComparison.Ordinal)) { continue; }
        string key = a[i][2..];
        if (i + 1 < a.Length && !a[i + 1].StartsWith("--", StringComparison.Ordinal)) { d[key] = a[++i]; } else { d[key] = "true"; }
    }
    return d;
}
static void Add(Dictionary<string, List<string>> d, string k, string v) { if (!d.TryGetValue(k, out var l)) { d[k] = l = new(); } l.Add(v); }
static DateTime Floor(DateTime t) => new(t.Year, t.Month, t.Day, t.Hour, t.Minute, 0, DateTimeKind.Utc);
static long Ms(DateTime t) => new DateTimeOffset(t).ToUnixTimeMilliseconds();
static decimal D(JsonElement e) => decimal.Parse(e.GetString()!, NumberStyles.Float, CultureInfo.InvariantCulture);
static string Short(string s) => (s.Length > 160 ? s[..157] + "..." : s).Replace("|", "\\|");

record LogLine(string Text, DateTime? Ts, string Lvl, string Cat, string Msg);
record Heartbeat(DateTime At, long Processed, long Data, int OrdersOpen, int PositionsOpen, long Events, long Pending);
record Fill(DateTime At, string Id, string Side, decimal Qty, decimal Px, decimal Fee, string FeeCcy, string Liq);
record Kline(DateTime Start, decimal Open, decimal High, decimal Low, decimal Close);

sealed class Ema(int period)
{
    readonly decimal _alpha = 2m / (period + 1m);
    int _count;
    bool _has;
    public decimal Value { get; private set; }
    public bool Ready => _count >= period;
    public void Update(decimal v)
    {
        if (!_has) { Value = v; _has = true; }
        else if (v != Value) { Value = _alpha * v + (1m - _alpha) * Value; }
        _count++;
    }
}
