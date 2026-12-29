using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;

namespace TaskbarKitty
{
    /// <summary>What she wears for the weather, besides a hat.</summary>
    public enum Dress { None, Umbrella, Scarf }

    /// <summary>Asks open-meteo.com about the weather in the one place she was told about. Asks nothing at all until then.</summary>
    public sealed class Weather
    {
        const double Every = 30 * 60, Stale = 3 * 60 * 60;

        readonly Action<string, string> set;
        readonly Func<string, byte[]> download;
        string lat, lon;
        double next, age;
        Task<Answer> asking;

        sealed class Answer { public string Lat, Lon, Place, Said; public Dress? Wear; }

        /// <summary>Where, or empty when she doesn't dress for the weather.</summary>
        public string Place { get; private set; } = "";
        public Dress Wear { get; private set; }

        /// <param name="download">Fetches an address, or throws an IOException.</param>
        public Weather(Func<string, string> get, Action<string, string> set, Func<string, byte[]> download)
        {
            this.set = set; this.download = download;
            var p = get("Weather").Split(new[] { ',' }, 3);
            if (p.Length == 3 && Number(p[0], out _) && Number(p[1], out _)) { lat = p[0]; lon = p[1]; Place = p[2]; }
        }

        /// <summary>Looks a place up. The answer comes out of <see cref="Tick"/>. Empty stops it.</summary>
        public void Set(string typed)
        {
            asking = null;                          // whatever was on its way is about another place
            typed = typed.Trim();
            if (typed == "") { Place = ""; Wear = Dress.None; set("Weather", ""); return; }
            asking = Task.Run(() =>
            {
                try
                {
                    var found = Find(download("https://geocoding-api.open-meteo.com/v1/search?count=1&language=en&format=json&name=" + Uri.EscapeDataString(typed)));
                    if (found == null) return new Answer { Said = "I couldn't find " + typed + " on the map." };
                    return found;
                }
                catch (Exception e) when (Expected(e)) { return new Answer { Said = "I couldn't look up the weather. Is there internet?" }; }
            });
        }

        /// <returns>Something to say, or null.</returns>
        public string Tick(double dt)
        {
            next -= dt; age += dt;
            if (age > Stale) Wear = Dress.None;     // no news for hours: better no umbrella than the wrong one
            if (asking != null)
            {
                if (!asking.IsCompleted) return null;
                var a = asking.Status == TaskStatus.RanToCompletion ? asking.Result : new Answer();
                asking = null;
                if (a.Wear != null) { Wear = a.Wear.Value; age = 0; }
                else if (a.Place == null) next = Math.Min(next, 5 * 60);         // no answer: ask again sooner
                if (a.Place == null) return a.Said;
                lat = a.Lat; lon = a.Lon; Place = a.Place; Wear = Dress.None; next = 0;
                set("Weather", lat + "," + lon + "," + Place);
                return "I'll dress for the weather in " + Place + ".";
            }
            if (Place == "" || next > 0) return null;
            next = Every;
            string url = "https://api.open-meteo.com/v1/forecast?current=temperature_2m,weather_code&latitude=" + lat + "&longitude=" + lon;
            asking = Task.Run(() =>
            {
                try { return new Answer { Wear = Read(download(url)) }; }
                catch (Exception e) when (Expected(e)) { return new Answer(); }
            });
            return null;
        }

        static bool Expected(Exception e) { return e is IOException || e is XmlException || e is FormatException; }

        static XElement Parse(byte[] json)
        {
            using (var reader = JsonReaderWriterFactory.CreateJsonReader(json, XmlDictionaryReaderQuotas.Max))
                return reader.IsStartElement() ? XElement.Load(reader) : throw new FormatException();
        }

        static bool Number(string s, out double v) { return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v); }

        static Answer Find(byte[] json)
        {
            var hit = Parse(json).Elements("results").Elements("item").FirstOrDefault();
            string name = (string)hit?.Element("name"), country = (string)hit?.Element("country");
            if (string.IsNullOrEmpty(name) || !Number((string)hit.Element("latitude"), out double lat) || !Number((string)hit.Element("longitude"), out double lon)) return null;
            // Two decimals is about a kilometre: enough for the weather, and no closer than it needs to be.
            return new Answer { Lat = lat.ToString("0.00", CultureInfo.InvariantCulture), Lon = lon.ToString("0.00", CultureInfo.InvariantCulture), Place = name + (string.IsNullOrEmpty(country) ? "" : ", " + country) };
        }

        /// <summary>What to wear, from the service's answer.</summary>
        public static Dress Read(byte[] json)
        {
            var now = Parse(json).Element("current");
            if (!Number((string)now?.Element("weather_code"), out double code) || !Number((string)now.Element("temperature_2m"), out double warm)) throw new FormatException();
            bool snow = code >= 71 && code <= 77 || code == 85 || code == 86;
            // 51, the lightest drizzle, is a forecast of next to nothing: mostly it is dry outside.
            if (code > 51 && !snow) return Dress.Umbrella;          // drizzle, rain, showers and thunder
            return snow || warm <= 5 ? Dress.Scarf : Dress.None;
        }
    }
}
