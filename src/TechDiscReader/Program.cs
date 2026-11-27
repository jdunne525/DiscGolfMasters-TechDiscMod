// TechDiscReader - the TechDisc V2 API at the command line.
//
//   dotnet run --project src\TechDiscReader -- time
//   dotnet run --project src\TechDiscReader -- discs
//   dotnet run --project src\TechDiscReader -- latest
//   dotnet run --project src\TechDiscReader -- throw <id>
//   dotnet run --project src\TechDiscReader -- discs --raw-out <path>
//   dotnet run --project src\TechDiscReader -- watch [--max-throws 3] [--json-out <file>]
//   dotnet run --project src\TechDiscReader -- token
//   dotnet run --project src\TechDiscReader -- set-token <token>
//
// Nothing prints the play token. It comes from --token, then TECHDISC_PLAY_TOKEN, then the
// token file in the game's data folder (see TechDiscTokenStore.cs).
//
// Every timestamp in the output is the server's clock: it is either the value the server
// sent, or the anchored server clock advanced by a monotonic elapsed measurement. This
// PC's clock appears once, as a reported drift figure, and nothing decides anything from it.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TechDiscInput;
using TechDiscReader;

internal static class Program
{
    private static bool _quiet;

    private static int Main(string[] args)
    {
        var o = ParseArgs(args);
        if (o == null) return 1;
        if (o.Command == "help" || o.Command == "")
        {
            Usage();
            return 0;
        }

        Console.OutputEncoding = Encoding.UTF8;
        var tokenPath = TechDiscTokenStore.TokenPath(o.TokenFile);
        string token, source;
        if (o.Anonymous)
        {
            // deliberately unauthenticated: what the API says when no token is sent
            token = "";
            source = "none";
        }
        else if (!string.IsNullOrWhiteSpace(o.Token))
        {
            token = o.Token;
            source = "argument";
        }
        else
        {
            token = TechDiscTokenStore.ReadToken(tokenPath, out source);
            if (string.IsNullOrEmpty(source)) source = "none";
        }

        switch (o.Command)
        {
            case "token":
                ReportToken(tokenPath, token, string.IsNullOrEmpty(token) ? "none" : source);
                return string.IsNullOrEmpty(token) ? 2 : 0;

            case "set-token":
                return SetToken(o, tokenPath);
        }

        if (string.IsNullOrWhiteSpace(token) && !o.Anonymous)
        {
            Console.Error.WriteLine($"no play token. Put it in {tokenPath} (tools\\techdisc-token.ps1 -Token <token>), " +
                                    $"or set {TechDiscTokenStore.EnvVar}, or pass --token. Run 'token' to see where it looks.");
            return 2;
        }

        using (var client = new TechDiscClient(o.BaseUrl, token, o.TimeoutSec))
        {
            if (!string.IsNullOrEmpty(o.TokenFile)) Console.WriteLine($"token file: {tokenPath}");
            Console.WriteLine($"base url: {client.BaseUrl}");

            var ct = new CancellationTokenSource().Token;
            switch (o.Command)
            {
                case "time": return RunTime(client, ct).Result;
                case "discs": return RunDiscs(client, ct, o).Result;
                case "latest": return RunLatest(client, ct, o).Result;
                case "throw": return RunThrow(client, ct, o, o.Arg).Result;
                case "watch": return RunWatch(client, ct, o, tokenPath).Result;
                default:
                    Usage();
                    return 1;
            }
        }
    }

    private static void Usage()
    {
        Console.WriteLine("usage: TechDiscReader <command> [options]");
        Console.WriteLine();
        Console.WriteLine("  time                 GET /v2/time - the connection heartbeat, and the cursor's source");
        Console.WriteLine("  discs                GET /v2/discs - the user's disc presets and their flight numbers");
        Console.WriteLine("  latest               GET /v2/throws/latest - the newest eligible throw (204 = none)");
        Console.WriteLine("  throw <id>           GET /v2/throws/<id> - one throw by id, no eligibility filter");
        Console.WriteLine("  watch                the documented new-throw loop: arm from /v2/time, long-poll, advance");
        Console.WriteLine("  token                where the play token lives, whether it is set, when it expires");
        Console.WriteLine("  set-token <token>    write the play token into the game's data folder (never prints it)");
        Console.WriteLine();
        Console.WriteLine("options:");
        Console.WriteLine($"  --base-url <url>      default {TechDiscClient.DefaultBaseUrl}");
        Console.WriteLine("  --token <token>       use this token instead of the file");
        Console.WriteLine($"  --token-file <path>   token file instead of {TechDiscTokenStore.DefaultTokenPath()}");
        Console.WriteLine("  --json-out <path>     append each throw as one JSON line (default: the game data folder)");
        Console.WriteLine("  --raw-out <path>      write this response's JSON verbatim: one throw object for");
        Console.WriteLine("                        latest / throw, the preset array for discs. It is the API's own");
        Console.WriteLine("                        bytes, so tools/techdisc-stub.py --replay can serve it back as a");
        Console.WriteLine("                        test throw - a throw already on the account, thrown again in game");
        Console.WriteLine("  --window-sec <n>      how wide 'recent' is, on the server clock (default 120)");
        Console.WriteLine("  --max-throws <n>      stop the watch after n throws");
        Console.WriteLine("  --max-empty-waits <n> stop the watch after n 204 waits");
        Console.WriteLine("  --max-repeats <n>     stop the watch after n throws in a row already handled");
        Console.WriteLine("  --max-skew-wait <n>   ceiling on the hold that gets the cursor past a throw");
        Console.WriteLine("                        stamped ahead of server time (default 300)");
        Console.WriteLine("  --timeout-sec <n>     HTTP timeout; must exceed the API's 60 s wait (default 95)");
        Console.WriteLine("  --quiet               no per-request chatter");
        Console.WriteLine("  --anonymous           send no Authorization header, to see what the API asks for");
    }

    private sealed class Options
    {
        public string Command;
        public string Arg;
        public string BaseUrl = TechDiscClient.DefaultBaseUrl;
        public string Token;
        public string TokenFile;
        public string JsonOut;
        public string RawOut;
        public double WindowSec = 120;
        public int MaxThrows;
        public int MaxEmptyWaits;
        public int MaxRepeatSkips = 8;
        public double MaxSkewWaitSec = 300;
        public int TimeoutSec = 95;
        public bool Anonymous;
    }

    private static Options ParseArgs(string[] args)
    {
        var o = new Options();
        try
        {
        for (var i = 0; i < args.Length; i++)
        {
            var a = args[i];
            switch (a)
            {
                case "--base-url": o.BaseUrl = Need(args, ref i, a); break;
                case "--token": o.Token = Need(args, ref i, a); break;
                case "--token-file": o.TokenFile = Need(args, ref i, a); break;
                case "--json-out": o.JsonOut = Need(args, ref i, a); break;
                case "--raw-out": o.RawOut = Need(args, ref i, a); break;
                case "--window-sec": o.WindowSec = double.Parse(Need(args, ref i, a), CultureInfo.InvariantCulture); break;
                case "--max-throws": o.MaxThrows = int.Parse(Need(args, ref i, a), CultureInfo.InvariantCulture); break;
                case "--max-empty-waits": o.MaxEmptyWaits = int.Parse(Need(args, ref i, a), CultureInfo.InvariantCulture); break;
                case "--max-repeats": o.MaxRepeatSkips = int.Parse(Need(args, ref i, a), CultureInfo.InvariantCulture); break;
                case "--max-skew-wait": o.MaxSkewWaitSec = double.Parse(Need(args, ref i, a), CultureInfo.InvariantCulture); break;
                case "--timeout-sec": o.TimeoutSec = int.Parse(Need(args, ref i, a), CultureInfo.InvariantCulture); break;
                case "--quiet": _quiet = true; break;
                case "--anonymous": o.Anonymous = true; break;
                case "-h":
                case "--help": o.Command = "help"; return o;
                default:
                    if (a.StartsWith("--"))
                    {
                        Console.Error.WriteLine($"unknown option {a}");
                        return null;
                    }
                    if (o.Command == null) { o.Command = a; continue; }
                    if (o.Arg == null) { o.Arg = a; continue; }
                    Console.Error.WriteLine($"too many arguments (extra {a})");
                    return null;
            }
        }
        return o;
        }
        catch (ArgumentException e)
        {
            Console.Error.WriteLine(e.Message);
            return null;
        }
    }

    private static string Need(string[] args, ref int i, string name)
    {
        if (i + 1 >= args.Length) throw new ArgumentException($"{name} needs a value");
        return args[++i];
    }

    // ---- commands ---------------------------------------------------------------------

    private static void ReportToken(string path, string token, string source)
    {
        Console.WriteLine($"token file:  {path}");
        Console.WriteLine($"data dir:    {TechDiscTokenStore.DataDir()}");
        Console.WriteLine($"env var:     {TechDiscTokenStore.EnvVar} (set: {!string.IsNullOrEmpty(Environment.GetEnvironmentVariable(TechDiscTokenStore.EnvVar))})");
        Console.WriteLine($"token:       {TechDiscTokenStore.Describe(token)} from {source}");
        if (TechDiscTokenStore.TryReadExpiryMs(token, out var expMs))
        {
            Console.WriteLine($"expires:     {ServerClock.FormatUtc(expMs)} (per the token's own exp claim)");
        }
        else
        {
            Console.WriteLine("expires:     not readable from the token (not a JWT with an exp claim)");
        }
    }

    private static int SetToken(Options o, string path)
    {
        var token = o.Arg;
        if (string.IsNullOrWhiteSpace(token) && !o.Anonymous)
        {
            Console.Error.WriteLine("set-token needs the token as its argument (or pipe it: echo <token> | tools\\techdisc-token.ps1 -FromStdin)");
            return 1;
        }
        try
        {
            TechDiscTokenStore.Write(path, token);
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"could not write {path}: {e.Message}");
            return 1;
        }
        Console.WriteLine($"wrote the play token to {path}");
        ReportToken(path, token, "file");
        return 0;
    }

    private static async Task<int> RunTime(TechDiscClient client, CancellationToken ct)
    {
        var r = await client.GetTimeAsync(ct);
        Print($"GET {client.BaseUrl}/v2/time -> HTTP {r.Status}");
        if (!r.Ok) return Fail(r);
        var j = r.Json();
        var status = MiniJson.Text(j, "status");
        if (!MiniJson.TryLong(j, "time", out var ms)) return Fail(new ApiResult { Status = r.Status, Body = r.Body, Error = "no time field" });
        ServerClock.Anchor(ms);
        Print($"server time: {ms} ({ServerClock.FormatUtc(ms)})  status={status ?? "?"}");
        Print($"local clock drift vs the server: {ServerClock.LocalDriftSec(ms):+0.0;-0.0} s " +
              "(reported only - no cursor and no recency check uses the local clock)");
        return 0;
    }

    private static async Task<int> RunDiscs(TechDiscClient client, CancellationToken ct, Options o)
    {
        var r = await client.GetDiscsAsync(ct);
        Print($"GET {client.BaseUrl}/v2/discs -> HTTP {r.Status}");
        if (!r.Ok) return Fail(r);
        WriteRaw(o, r.Body);
        var discs = DiscPreset.FromJson(r.Body);
        Console.WriteLine($"{discs.Count} disc preset(s) (the API returns at most 100, with no paging):");
        foreach (var d in discs)
        {
            var sim = d.FlightNumbers != null &&
                      MiniJson.TryDouble(d.FlightNumbers, "speed", out var s) && s >= 0 && s <= 14 &&
                      MiniJson.TryDouble(d.FlightNumbers, "glide", out var g) && g >= 1 && g <= 6 &&
                      MiniJson.TryDouble(d.FlightNumbers, "turn", out var tn) && tn >= -4 && tn <= 3 &&
                      MiniJson.TryDouble(d.FlightNumbers, "weight", out var w) && w >= 135 && w <= 180;
            Console.WriteLine("  " + d.Summary() + (sim ? "" : "  [not usable for simulation: a flight number is missing or out of range]"));
        }
        return 0;
    }

    private static async Task<int> RunLatest(TechDiscClient client, CancellationToken ct, Options o)
    {
        await RunTime(client, ct);
        var r = await client.GetLatestAsync(ct);
        Print($"GET {client.BaseUrl}/v2/throws/latest -> HTTP {r.Status}");
        if (r.NoContent)
        {
            Console.WriteLine("no eligible throw exists for this account");
            return 0;
        }
        if (!r.Ok) return Fail(r);
        var t = ThrowRecord.FromJson(r.Body);
        if (t == null) return Fail(new ApiResult { Status = r.Status, Body = r.Body, Error = "body is not a throw object" });
        WriteRaw(o, r.Body);
        ReportThrow(t, o, "latest");
        return 0;
    }

    private static async Task<int> RunThrow(TechDiscClient client, CancellationToken ct, Options o, string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            Console.Error.WriteLine("throw needs an id: TechDiscReader throw <id>  (ids are the TechDisc throw-log document ids; " +
                                    "the API has no list endpoint, so an old throw can only be read by the id the app shows for it)");
            return 1;
        }
        await RunTime(client, ct);
        var r = await client.GetThrowByIdAsync(id, ct);
        Print($"GET {client.BaseUrl}/v2/throws/{id} -> HTTP {r.Status}");
        if (!r.Ok) return Fail(r);
        var t = ThrowRecord.FromJson(r.Body);
        if (t == null) return Fail(new ApiResult { Status = r.Status, Body = r.Body, Error = "body is not a throw object" });
        WriteRaw(o, r.Body);
        ReportThrow(t, o, "by id");
        return 0;
    }

    private static async Task<int> RunWatch(TechDiscClient client, CancellationToken ct, Options o, string tokenPath)
    {
        var sink = new ConsoleSink(o.JsonOut ?? Path.Combine(TechDiscTokenStore.DataDir(), TechDiscTokenStore.ThrowLogFileName), o.WindowSec);
        var watch = new ThrowWatch(client, sink)
        {
            RecentWindowSec = o.WindowSec,
            MaxThrows = o.MaxThrows,
            MaxEmptyWaits = o.MaxEmptyWaits,
            MaxRepeatSkips = o.MaxRepeatSkips,
            MaxSkewWaitSec = o.MaxSkewWaitSec,
            TokenFileHint = tokenPath,
        };
        Console.WriteLine($"throw log: {sink.JsonOut}");
        Console.WriteLine($"recent window: {o.WindowSec:0.#} s, measured against the server clock");
        await watch.RunAsync(ct);
        return sink.AuthFailed ? 2 : 0;
    }

    /// <summary>
    /// The response body as the API sent it, to a file. Nothing in it is invented and nothing
    /// is filtered: what lands there is what the stub's replay option answers with,
    /// restamped to the stub's clock, so a throw this account already made can be thrown in
    /// the game as a test throw. It holds the account's own data, so it belongs in scratch
    /// output (_sandbox/, not in git) rather than in the repository.
    /// </summary>
    private static void WriteRaw(Options o, string body)
    {
        if (string.IsNullOrEmpty(o.RawOut)) return;
        try
        {
            var dir = Path.GetDirectoryName(o.RawOut);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(o.RawOut, body ?? "", new UTF8Encoding(false));
            Console.WriteLine($"raw json: {o.RawOut}");
        }
        catch (Exception e)
        {
            Console.WriteLine($"could not write {o.RawOut}: {e.Message}");
        }
    }

    private static void ReportThrow(ThrowRecord t, Options o, string how)
    {
        var age = t.HasThrowTime ? ServerClock.AgeSec(t.ThrowTimeMs) : double.NaN;
        var recent = t.HasThrowTime && ServerClock.IsRecent(t.ThrowTimeMs, o.WindowSec);
        Console.WriteLine($"  {how}: {t.Summary()}");
        Console.WriteLine($"  {(HasThrowTimeText(t, age))}; recent within {o.WindowSec:0.#} s of server time = {Lower(recent)}");
        if (!t.HasAllFourNumbers && !t.IsLowSpeed)
            Console.WriteLine("  note: this throw did not carry all four of speed / spin / hyzer / launch, " +
                              "so the game keeps its own value for whichever is missing");
    }

    private static string Lower(bool v) => v ? "true" : "false";

    /// <summary>How old a throw is on the server clock, said plainly.</summary>
    private static string DescribeAge(long throwTimeMs, double ageSec)
    {
        if (double.IsNaN(ageSec)) return "no server clock anchor, so its age is unknown";
        if (ageSec < 0)
            // Only a stamp past the tolerance is the device-clock skew the API documents;
            // a fraction of a second is the round trip, and the throw is still recent.
            return ServerClock.IsAhead(throwTimeMs)
                ? $"its throwTime is {-ageSec:0.#} s ahead of server time (device clock skew, past the {ServerClock.SkewToleranceMs / 1000.0:0.#} s tolerance)"
                : $"its throwTime is {-ageSec:0.00} s ahead of server time (round trip, within tolerance)";
        var a = ageSec;
        if (a < 120) return $"it is {a:0.#} s old, measured against the server clock";
        if (a < 7200) return $"it is {a / 60:0.#} min old, measured against the server clock";
        if (a < 172800) return $"it is {a / 3600:0.#} h old, measured against the server clock";
        return $"it is {a / 86400:0.#} d old, measured against the server clock";
    }

    private static string HasThrowTimeText(ThrowRecord t, double age) =>
        t.HasThrowTime ? DescribeAge(t.ThrowTimeMs, age) : "this throw carried no throwTime, so its age is unknown";

    private sealed class ConsoleSink : IWatchSink
    {
        public readonly string JsonOut;
        private readonly double _windowSec;
        public bool AuthFailed;

        public ConsoleSink(string jsonOut, double windowSec) { JsonOut = jsonOut; _windowSec = windowSec; }

        public void OnServerTime(long serverTimeMs, double localDriftSec)
        {
            Console.WriteLine($"armed on server time {serverTimeMs} ({ServerClock.FormatUtc(serverTimeMs)}); " +
                              $"local clock is {localDriftSec:+0.0;-0.0} s off (reported only)");
        }

        public void OnThrow(ThrowRecord t, double ageSec, bool recent)
        {
            Console.WriteLine($"NEW THROW: {t.Summary()}");
            Console.WriteLine($"           {DescribeAge(t.ThrowTimeMs, ageSec)}; recent within {_windowSec:0.#} s of server time = {Lower(recent)}");
            Append(t);
        }

        public void OnInfo(string message) => Console.WriteLine(message);

        public void OnProblem(string message)
        {
            if (message.StartsWith("token rejected")) AuthFailed = true;
            Console.WriteLine("PROBLEM: " + message);
        }

        private void Append(ThrowRecord t)
        {
            if (string.IsNullOrEmpty(JsonOut) || t.RawJson == null) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(JsonOut) ?? ".");
                var line = "{\"receivedAtServerMs\":" + ServerClock.NowMs.ToString(CultureInfo.InvariantCulture) +
                           ",\"ageSec\":" + (double.IsNaN(ServerClock.AgeSec(t.ThrowTimeMs)) ? "\"nan\"" :
                                ServerClock.AgeSec(t.ThrowTimeMs).ToString("0.###", CultureInfo.InvariantCulture)) +
                           ",\"recent\":" + (ServerClock.IsRecent(t.ThrowTimeMs, _windowSec) ? "true" : "false") +
                           ",\"throw\":" + t.RawJson + "}\n";
                File.AppendAllText(JsonOut, line, new UTF8Encoding(false));
            }
            catch (Exception e)
            {
                Console.WriteLine($"could not append to {JsonOut}: {e.Message}");
            }
        }
    }

    private static void Print(string line)
    {
        if (!_quiet) Console.WriteLine(line);
    }

    private static int Fail(ApiResult r)
    {
        Console.Error.WriteLine($"  {r.ErrorMessage()}{(r.Body == "" ? "" : "  body: " + r.Body)}");
        return 2;
    }
}
