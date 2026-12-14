using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Windows.Data.Json;
using Windows.Storage;

namespace MIDPlay.Common
{
    /// <summary>
    /// Runtime translations from Assets/langs/*.json (the same files as the J2ME and Android
    /// versions), switchable inside the app. Keys are dotted paths such as "menu.search".
    /// </summary>
    public static class Lang
    {
        public static readonly string[] Codes = { "en", "vi", "tr", "pl", "he" };

        private static Dictionary<string, string> current = new Dictionary<string, string>();
        private static Dictionary<string, string> fallback = new Dictionary<string, string>();

        public static string Code { get; private set; }

        public static bool IsRightToLeft
        {
            get { return Code == "he"; }
        }

        public static async Task LoadAsync(string code)
        {
            if (fallback.Count == 0) fallback = await ReadAsync("en");
            Code = code;
            current = code == "en" ? fallback : await ReadAsync(code);
        }

        public static string T(string key)
        {
            string v;
            if (current.TryGetValue(key, out v)) return v;
            if (fallback.TryGetValue(key, out v)) return v;
            return key;
        }

        public static string T(string key, string arg)
        {
            return T(key).Replace("{0}", arg);
        }

        /// <summary>Lower-case the way Metro headers are written (culture-aware, e.g. Turkish i).</summary>
        public static string Lower(string s)
        {
            return s.ToLower();
        }

        private static async Task<Dictionary<string, string>> ReadAsync(string code)
        {
            Dictionary<string, string> map = new Dictionary<string, string>();
            try
            {
                StorageFile f = await StorageFile.GetFileFromApplicationUriAsync(
                    new Uri("ms-appx:///Assets/langs/" + code + ".json"));
                JsonObject o;
                if (JsonObject.TryParse(await FileIO.ReadTextAsync(f), out o)) Flatten("", o, map);
            }
            catch (Exception)
            {
                // missing language: English fallback
            }
            return map;
        }

        private static void Flatten(string prefix, JsonObject o, Dictionary<string, string> map)
        {
            foreach (KeyValuePair<string, IJsonValue> kv in o)
            {
                if (kv.Value.ValueType == JsonValueType.Object) Flatten(prefix + kv.Key + ".", kv.Value.GetObject(), map);
                else if (kv.Value.ValueType == JsonValueType.String) map[prefix + kv.Key] = kv.Value.GetString();
            }
        }
    }
}
