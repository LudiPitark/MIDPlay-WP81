using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using MIDPlay.Shared;
using Windows.Data.Json;
using Windows.Foundation.Collections;
using Windows.Storage;

namespace MIDPlay.Common
{
    /// <summary>
    /// Persistent data: small settings in LocalSettings, lists (favorites, custom playlists, recent)
    /// in JSON files in LocalFolder (LocalSettings values are capped at 8 KB). Loaded once at
    /// start-up; every change is written back in the background.
    /// </summary>
    public static class Store
    {
        public const string SearchPlaylist = "media.playlist";
        public const string SearchAlbum = "media.album";
        public const string SearchTrack = "media.track";
        public static readonly string[] Qualities = { "128kbps", "320kbps" };
        private const int RecentMax = 30;

        private static List<Playlist> favorites = new List<Playlist>();
        private static Dictionary<string, List<Track>> custom = new Dictionary<string, List<Track>>();
        private static List<RecentItem> recent = new List<RecentItem>();
        private static readonly SemaphoreSlim writeGate = new SemaphoreSlim(1);

        private static IPropertySet S
        {
            get { return ApplicationData.Current.LocalSettings.Values; }
        }

        // ------------------------------------------------------------------ settings
        private static string Get(string key, string def)
        {
            object v;
            return S.TryGetValue(key, out v) && v is string ? (string)v : def;
        }

        private static bool GetBool(string key, bool def)
        {
            object v;
            return S.TryGetValue(key, out v) && v is bool ? (bool)v : def;
        }

        public static string Language
        {
            get { return Get("lang", "en"); }
            set { S["lang"] = value; }
        }

        public static string Service
        {
            get { return Get("service", Catalog.Services[0]); }
            set { S["service"] = value; }
        }

        public static string ServerUrl
        {
            get { return Get("server", Catalog.DefaultServer); }
            set { S["server"] = value; }
        }

        public static string Quality
        {
            get { return Get("quality", Qualities[0]); }
            set { S["quality"] = value; }
        }

        public static string SearchType
        {
            get { return Get("searchType", SearchPlaylist); }
            set { S["searchType"] = value; }
        }

        public static bool SaveLastSession
        {
            get { return GetBool("saveSession", true); }
            set { S["saveSession"] = value; }
        }

        public static bool Thumbnails
        {
            get { return GetBool("thumbs", true); }
            set { S["thumbs"] = value; }
        }

        public static bool Shuffle
        {
            get { return GetBool(Msg.KeyShuffle, false); }
            set { S[Msg.KeyShuffle] = value; }
        }

        public static int Repeat
        {
            get
            {
                object v;
                return S.TryGetValue(Msg.KeyRepeat, out v) && v is int ? (int)v : Msg.RepeatAll;
            }
            set { S[Msg.KeyRepeat] = value; }
        }

        // ------------------------------------------------------------------ load / save
        public static async Task LoadAsync()
        {
            JsonArray a = await ReadArrayAsync("favorites.json");
            favorites = new List<Playlist>();
            foreach (IJsonValue v in a)
            {
                if (v.ValueType != JsonValueType.Object) continue;
                Playlist p = Playlist.FromJson(v.GetObject());
                if (p != null && p.Key.Length > 0) favorites.Add(p);
            }

            custom = new Dictionary<string, List<Track>>();
            JsonObject lists = await ReadObjectAsync("playlists.json");
            foreach (KeyValuePair<string, IJsonValue> kv in lists)
            {
                if (kv.Value.ValueType == JsonValueType.Array) custom[kv.Key] = Track.ListFromJson(kv.Value.Stringify());
            }

            recent = new List<RecentItem>();
            foreach (IJsonValue v in await ReadArrayAsync("recent.json"))
            {
                if (v.ValueType != JsonValueType.Object) continue;
                RecentItem r = RecentItem.FromJson(v.GetObject());
                if (r != null) recent.Add(r);
            }
        }

        private static async Task<string> ReadTextAsync(string name)
        {
            try
            {
                StorageFile f = await ApplicationData.Current.LocalFolder.GetFileAsync(name);
                return await FileIO.ReadTextAsync(f);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static async Task<JsonArray> ReadArrayAsync(string name)
        {
            JsonArray a;
            string s = await ReadTextAsync(name);
            return s != null && JsonArray.TryParse(s, out a) ? a : new JsonArray();
        }

        private static async Task<JsonObject> ReadObjectAsync(string name)
        {
            JsonObject o;
            string s = await ReadTextAsync(name);
            return s != null && JsonObject.TryParse(s, out o) ? o : new JsonObject();
        }

        private static async void Write(string name, string content)
        {
            await writeGate.WaitAsync();
            try
            {
                StorageFile f = await ApplicationData.Current.LocalFolder.CreateFileAsync(
                    name, CreationCollisionOption.ReplaceExisting);
                await FileIO.WriteTextAsync(f, content);
            }
            catch (Exception)
            {
                // best effort; the in-memory copy stays correct
            }
            finally
            {
                writeGate.Release();
            }
        }

        private static void SaveFavorites()
        {
            JsonArray a = new JsonArray();
            foreach (Playlist p in favorites) a.Add(p.ToJson());
            Write("favorites.json", a.Stringify());
        }

        private static void SaveCustom()
        {
            JsonObject o = new JsonObject();
            foreach (KeyValuePair<string, List<Track>> kv in custom)
            {
                JsonArray a;
                JsonArray.TryParse(Track.ListToJson(kv.Value), out a);
                o[kv.Key] = a ?? new JsonArray();
            }
            Write("playlists.json", o.Stringify());
        }

        // ------------------------------------------------------------------ favorites
        public static IList<Playlist> Favorites
        {
            get { return new ReadOnlyCollection<Playlist>(favorites); }
        }

        public static IList<Playlist> CustomPlaylists
        {
            get { return favorites.FindAll(p => p.IsCustom); }
        }

        /// <returns>false if already there</returns>
        public static bool AddFavorite(Playlist p)
        {
            if (favorites.Exists(f => f.Key == p.Key)) return false;
            favorites.Insert(0, p);
            SaveFavorites();
            return true;
        }

        public static void RemoveFavorite(Playlist p)
        {
            favorites.RemoveAll(f => f.Key == p.Key);
            if (custom.Remove(p.Key)) SaveCustom();
            SaveFavorites();
        }

        public static void RenameFavorite(Playlist p, string name)
        {
            foreach (Playlist f in favorites) if (f.Key == p.Key) f.Name = name;
            p.Name = name;
            SaveFavorites();
        }

        public static void MoveFavorite(int from, int to)
        {
            if (from < 0 || to < 0 || from >= favorites.Count || to >= favorites.Count) return;
            Playlist p = favorites[from];
            favorites.RemoveAt(from);
            favorites.Insert(to, p);
            SaveFavorites();
        }

        public static Playlist CreateCustomPlaylist(string name)
        {
            Playlist p = new Playlist();
            p.Key = "custom_" + DateTime.UtcNow.Ticks;
            p.Name = name;
            AddFavorite(p);
            return p;
        }

        internal static List<Track> CustomTracks(Playlist p)
        {
            List<Track> t;
            return custom.TryGetValue(p.Key, out t) ? new List<Track>(t) : new List<Track>();
        }

        internal static void SetCustomTracks(Playlist p, List<Track> tracks)
        {
            custom[p.Key] = new List<Track>(tracks);
            SaveCustom();
        }

        /// <returns>false if the track is already in the playlist</returns>
        internal static bool AddToCustom(Playlist p, Track t)
        {
            List<Track> list = CustomTracks(p);
            if (list.Exists(x => x.IsSame(t))) return false;
            list.Add(t);
            SetCustomTracks(p, list);
            return true;
        }

        internal static void RemoveFromCustom(Playlist p, Track t)
        {
            List<Track> list = CustomTracks(p);
            list.RemoveAll(x => x.IsSame(t));
            SetCustomTracks(p, list);
        }

        // ------------------------------------------------------------------ recent
        public static IList<RecentItem> Recent
        {
            get { return new ReadOnlyCollection<RecentItem>(recent); }
        }

        internal static void RecordRecent(RecentItem item)
        {
            recent.RemoveAll(r => r.Id == item.Id);
            recent.Insert(0, item);
            if (recent.Count > RecentMax) recent.RemoveRange(RecentMax, recent.Count - RecentMax);
            JsonArray a = new JsonArray();
            foreach (RecentItem r in recent) a.Add(r.ToJson());
            Write("recent.json", a.Stringify());
        }

        public static void ClearRecent()
        {
            recent.Clear();
            Write("recent.json", "[]");
        }
    }
}
