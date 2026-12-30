using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace TaskbarKitty
{
    /// <summary>
    /// Wakes a phone when the time is up, through the push service of whoever made its browser. There is no other way to reach a phone in a pocket.
    /// Nothing is in the message, so that service only learns that there was one: the words are on the phone already.
    /// </summary>
    public class Alerts : IDisposable
    {
        public const int LongestAddress = 1000;
        static readonly string[] Services = { ".push.apple.com", "fcm.googleapis.com", ".push.services.mozilla.com", ".notify.windows.com" };
        readonly ECDsa key;
        readonly string test;
        readonly HttpClient web = new(new SocketsHttpHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(15) };

        /// <summary>What a phone needs to know to let this server, and no other, wake it.</summary>
        public string PublicKey { get; }

        /// <param name="test">The start of one more address that may be used, for the tests.</param>
        public Alerts(string folder, string test)
        {
            this.test = test;
            string file = Path.Combine(folder, "alerts.key");
            key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            if (File.Exists(file)) key.ImportFromPem(File.ReadAllText(file));
            else
            {
                File.WriteAllText(file + ".new", key.ExportPkcs8PrivateKeyPem());
                if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(file + ".new", UnixFileMode.UserRead | UnixFileMode.UserWrite);
                File.Move(file + ".new", file, true);
            }
            var at = key.ExportParameters(false).Q;
            PublicKey = Text(new byte[] { 4 }.Concat(at.X).Concat(at.Y).ToArray());
        }

        static string Text(byte[] what) => Convert.ToBase64String(what).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        /// <summary>Only the services that browsers use. Or somebody could have this server knock on any door in the house.</summary>
        public bool Good(string address)
        {
            if (address.Length > LongestAddress || !Uri.TryCreate(address, UriKind.Absolute, out var at) || at.UserInfo != "") return false;
            if (!string.IsNullOrEmpty(test) && address.StartsWith(test, StringComparison.Ordinal)) return true;
            return at.Scheme == "https" && at.IsDefaultPort && Services.Any(s => s[0] == '.' ? at.Host.EndsWith(s, StringComparison.Ordinal) : at.Host == s);
        }

        string Pass(Uri to, DateTime utc)
        {
            string part = Text(Encoding.UTF8.GetBytes("{\"typ\":\"JWT\",\"alg\":\"ES256\"}")) + "." + Text(Encoding.UTF8.GetBytes(
                $"{{\"aud\":\"{to.GetLeftPart(UriPartial.Authority)}\",\"exp\":{(long)(utc.AddHours(12) - DateTime.UnixEpoch).TotalSeconds},\"sub\":\"https://github.com/mokingcs/taskbarkitty\"}}"));
            lock (key) return part + "." + Text(key.SignData(Encoding.ASCII.GetBytes(part), HashAlgorithmName.SHA256));
        }

        /// <returns>False when nobody lives at that address any more.</returns>
        public virtual async Task<bool> Ring(string address)
        {
            if (!Good(address)) return false;
            try
            {
                using var letter = new HttpRequestMessage(HttpMethod.Post, address) { Content = new ByteArrayContent(Array.Empty<byte>()) };
                letter.Headers.TryAddWithoutValidation("Authorization", $"vapid t={Pass(new Uri(address), DateTime.UtcNow)}, k={PublicKey}");
                // After ten minutes it is no news any more.
                letter.Headers.TryAddWithoutValidation("TTL", "600"); letter.Headers.TryAddWithoutValidation("Urgency", "high");
                using var answer = await web.SendAsync(letter);
                if ((int)answer.StatusCode is 404 or 410) return false;
                if (!answer.IsSuccessStatusCode) Console.Error.WriteLine($"An alert for a phone was turned down by {new Uri(address).Host}: {(int)answer.StatusCode}.");
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { Console.Error.WriteLine($"An alert for a phone did not reach {new Uri(address).Host}."); }
            return true;
        }

        public void Dispose() { web.Dispose(); key.Dispose(); GC.SuppressFinalize(this); }
    }
}
