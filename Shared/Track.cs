using System.Collections.Generic;
using Windows.Data.Json;

namespace MIDPlay.Shared
{
    /// <summary>
    /// A song, in the MIDPlay server's JSON shape: Key, Name, Url, Duration (s), Singer, Image.
    /// Compiled into both the app and the background audio task (linked file).
    /// </summary>
    internal sealed class Track
    {
        public string Key { get; set; }
        public string Name { get; set; }
        public string Url { get; set; }
        public int Duration { get; set; }
        public string Artist { get; set; }
        public string Image { get; set; }

        public Track()
        {
            Key = Name = Url = Artist = Image = "";
        }

        public bool IsSame(Track o)
        {
            if (o == null) return false;
            if (Key.Length > 0 && Key == o.Key) return true;
            return Name == o.Name && Artist == o.Artist && Duration == o.Duration;
        }

        /// <summary>Stable identity; server tracks carry no Key.</summary>
        public string Id
        {
            get { return Key.Length > 0 ? Key : Name + "|" + Artist; }
        }

        public static Track FromJson(JsonObject j)
        {
            if (j == null) return null;
            Track t = new Track();
            t.Key = Json.Str(j, "Key");
            t.Name = Json.Str(j, "Name");
            t.Url = Json.Str(j, "Url");
            t.Duration = (int)Json.Num(j, "Duration");
            t.Artist = Json.Str(j, "Singer");
            t.Image = Json.Str(j, "Image");
            return t;
        }

        public JsonObject ToJson()
        {
            JsonObject j = new JsonObject();
            j["Key"] = JsonValue.CreateStringValue(Key);
            j["Name"] = JsonValue.CreateStringValue(Name);
            j["Url"] = JsonValue.CreateStringValue(Url);
            j["Duration"] = JsonValue.CreateNumberValue(Duration);
            j["Singer"] = JsonValue.CreateStringValue(Artist);
            j["Image"] = JsonValue.CreateStringValue(Image);
            return j;
        }

        public static string ListToJson(IList<Track> tracks)
        {
            JsonArray a = new JsonArray();
            foreach (Track t in tracks) a.Add(t.ToJson());
            return a.Stringify();
        }

        public static List<Track> ListFromJson(string json)
        {
            List<Track> list = new List<Track>();
            JsonArray a;
            if (string.IsNullOrEmpty(json) || !JsonArray.TryParse(json, out a)) return list;
            foreach (IJsonValue v in a)
            {
                if (v.ValueType != JsonValueType.Object) continue;
                Track t = FromJson(v.GetObject());
                if (t != null) list.Add(t);
            }
            return list;
        }
    }

    /// <summary>Lenient accessors: missing keys or wrong types give defaults instead of throwing.</summary>
    internal static class Json
    {
        public static string Str(JsonObject o, string key)
        {
            IJsonValue v;
            if (o == null || !o.TryGetValue(key, out v)) return "";
            if (v.ValueType == JsonValueType.String) return v.GetString();
            if (v.ValueType == JsonValueType.Number) return v.GetNumber().ToString(System.Globalization.CultureInfo.InvariantCulture);
            return "";
        }

        public static double Num(JsonObject o, string key)
        {
            IJsonValue v;
            if (o == null || !o.TryGetValue(key, out v)) return 0;
            if (v.ValueType == JsonValueType.Number) return v.GetNumber();
            double d;
            if (v.ValueType == JsonValueType.String &&
                double.TryParse(v.GetString(), System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out d)) return d;
            return 0;
        }

        public static bool Bool(JsonObject o, string key)
        {
            IJsonValue v;
            if (o == null || !o.TryGetValue(key, out v)) return false;
            return v.ValueType == JsonValueType.Boolean && v.GetBoolean();
        }
    }
}
