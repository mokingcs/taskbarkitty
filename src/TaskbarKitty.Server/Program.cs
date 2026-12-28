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
        Console.WriteLine($"The link for {name}. Paste it on every PC in Taskbar Kitty, under Friends. It is shown only once, and works like a password:");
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

app.MapGet("/", () => "Meow. This is a Taskbar Kitty server.\n");
var rooms = new Rooms(people.Folder, people);
app.MapPost("/v1/sync", (Delegate)((HttpContext web) => Reply(web, (name, letter) => people.StoreOf(name).Answer(letter))));
app.MapPost("/v1/room", (Delegate)((HttpContext web) => Reply(web, (name, letter) => rooms.Answer(name, letter, DateTime.UtcNow))));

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
app.Run();
return 0;
