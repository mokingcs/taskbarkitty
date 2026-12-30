// Keeps what you and your cat achieve the same on all your PCs, and shows everybody who uses it who is studying.
// With no arguments it is the server. "add name", "remove name" and "list" look after who may use it, also while it runs.
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using TaskbarKitty;

var people = new People(Environment.GetEnvironmentVariable("KITTY_DATA") is { Length: > 0 } d ? d : "data");
string address = (Environment.GetEnvironmentVariable("KITTY_URL") is { Length: > 0 } u ? u : "http://your-server:8080").TrimEnd('/');

if (args.Length > 0)
{
    string name = args.Length == 2 ? args[1].ToLowerInvariant() : "";
    if (args[0] == "list" && args.Length == 1) foreach (string n in people.Names) Console.WriteLine(n);
    else if (args[0] is not ("add" or "remove") || !People.GoodName(name))
    {
        Console.Error.WriteLine("Use: add name, remove name, or list. A name is letters a to z, digits and dashes.");
        return 1;
    }
    else if (args[0] == "add")
    {
        Console.WriteLine($"The link for {name}. Paste it on every PC in Taskbar Kitty, under Friends, or open it on a phone. It is shown only once, and works like a password:");
        Console.WriteLine($"{address}#{people.Add(name)}");
    }
    else if (people.Remove(name)) Console.WriteLine($"{name}'s link no longer works.");
    else { Console.Error.WriteLine($"There is no {name}."); return 1; }
    return 0;
}

var builder = WebApplication.CreateSlimBuilder();
builder.Logging.SetMinimumLevel(LogLevel.Warning);
builder.WebHost.ConfigureKestrel(o => { o.AddServerHeader = false; o.Limits.MaxRequestBodySize = 4 << 20; });
var app = builder.Build();

// Your link in a phone's browser. The key comes after the #, which a browser never sends along, so it doesn't end up in anybody's log.
byte[] phone = Read("phone.html"), icon = Read("phone.png"), lettering = Read("nunito.woff2"), alert = Read("alert.js");
app.MapGet("/", (HttpContext web) =>
{
    web.Response.Headers.ContentSecurityPolicy = "default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; img-src 'self'; font-src 'self'; connect-src 'self'; worker-src 'self'; manifest-src data:; base-uri 'none'; form-action 'none'; frame-ancestors 'none'";
    web.Response.Headers["Referrer-Policy"] = "no-referrer";
    web.Response.Headers.CacheControl = "no-cache";
    return Results.Bytes(phone, "text/html; charset=utf-8");
});
app.MapGet("/phone.png", () => Results.Bytes(icon, "image/png"));
app.MapGet("/alert.js", (HttpContext web) => { web.Response.Headers.CacheControl = "no-cache"; return Results.Bytes(alert, "text/javascript"); });
app.MapGet("/nunito.woff2", (HttpContext web) => Keep(web, lettering, "font/woff2"));
// Anybody may ask for these: there are only as many as there are coats and hats, and they say nothing about who wears them.
app.MapGet("/cat.png", (HttpContext web, string look, int? hat, int? asleep) => Keep(web, Portrait.Of(look ?? "", hat ?? 0, asleep == 1), "image/png"));
using var alerts = new Alerts(people.Folder, Environment.GetEnvironmentVariable("KITTY_TEST_ALERTS"));
var rooms = new Rooms(people.Folder, people, alerts);
app.MapPost("/v1/sync", (Delegate)((HttpContext web) => Reply(web, (name, letter) => people.StoreOf(name).Answer(letter))));
app.MapPost("/v1/room", (Delegate)((HttpContext web) => Reply(web, (name, letter) => rooms.Answer(name, letter, DateTime.UtcNow))));

app.MapPost("/v1/phone", (Delegate)((HttpContext web) => Reply(web, (name, letter) =>
{
    // The minutes its clock is ahead, then what to do, if anything.
    var lines = letter.Length > 2000 ? new string[0] : System.Text.Encoding.UTF8.GetString(letter).Split('\n');
    if (lines.Length < 2 || !int.TryParse(lines[0], System.Globalization.NumberStyles.AllowLeadingSign, null, out int offset) || Math.Abs(offset) > 15 * 60) throw new FormatException("not a phone");
    return System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(rooms.Phone(name, lines[1..], offset, DateTime.UtcNow));
})));

static IResult Keep(HttpContext web, byte[] what, string kind)
{
    web.Response.Headers.CacheControl = "max-age=86400";
    return Results.Bytes(what, kind);
}

static byte[] Read(string name)
{
    using var from = typeof(People).Assembly.GetManifestResourceStream(name);
    using var all = new MemoryStream();
    from.CopyTo(all);
    return all.ToArray();
}

async Task<IResult> Reply(HttpContext web, Func<string, byte[], byte[]> answer)
{
    string sent = web.Request.Headers.Authorization.ToString();
    string name = sent.StartsWith("Bearer ", StringComparison.Ordinal) ? people.NameOf(sent[7..]) : null;
    if (name == null) return Results.StatusCode(401);
    using var letter = new MemoryStream();
    await web.Request.Body.CopyToAsync(letter, web.RequestAborted);
    try { return Results.Bytes(answer(name, letter.ToArray()), "text/plain"); }
    catch (FormatException) { return Results.StatusCode(400); }
}

Console.WriteLine(people.Names.Any() ? $"Taskbar Kitty server, for {string.Join(", ", people.Names)}." : "Taskbar Kitty server. Nobody can use it yet: run it with \"add name\" first.");
// Looks every second whose time is up.
_ = Task.Run(async () =>
{
    using var second = new System.Threading.PeriodicTimer(TimeSpan.FromSeconds(1));
    while (await second.WaitForNextTickAsync(app.Lifetime.ApplicationStopping))
        try { rooms.Ring(DateTime.UtcNow); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Console.Error.WriteLine(e.Message); }
});
app.Run();
return 0;
