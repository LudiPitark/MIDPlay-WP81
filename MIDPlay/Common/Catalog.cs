using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MIDPlay.Shared;
using Windows.Data.Json;
using Windows.Web.Http;

namespace MIDPlay.Common
{
    /// <summary>One page of results; HasMore mirrors the API's "GetMore":"yes".</summary>
    public sealed class ResultPage<T>
    {
        public List<T> Items { get; private set; }
        public bool HasMore { get; private set; }

        public ResultPage(List<T> items, bool hasMore)
        {
            Items = items;
            HasMore = hasMore;
        }
    }

    /// <summary>
    /// MIDPlay server client (same REST API as the J2ME and Android versions) plus the offline
    /// Demo catalogue. Services: NCT, SoundCloud, YTMusic, Spotify, Demo.
    /// </summary>
    public static class Catalog
    {
        public const string Demo = "Demo";
        public static readonly string[] Services = { "NCT", "SoundCloud", "YTMusic", "Spotify", Demo };
        public const string DefaultServer = "http://music.s60tube.io.vn";

        private static readonly HttpClient http = CreateClient();

        private static HttpClient CreateClient()
        {
            // always revalidate, so "refresh" and new pages aren't served from the HTTP cache
            var filter = new Windows.Web.Http.Filters.HttpBaseProtocolFilter();
            filter.CacheControl.ReadBehavior = Windows.Web.Http.Filters.HttpCacheReadBehavior.MostRecent;
            HttpClient c = new HttpClient(filter);
            c.DefaultRequestHeaders.UserAgent.TryParseAdd("MIDPlay-WP/1.0 (Windows Phone 8.1)");
            return c;
        }

        public static bool IsDemo
        {
            get { return Store.Service == Demo; }
        }

        public static string ServiceName(string code)
        {
            return code == Demo ? Lang.T("settings.service_demo") : code;
        }

        public static async Task<ResultPage<Playlist>> HotPlaylistsAsync(int page)
        {
            if (IsDemo) return DemoPage(page, DemoPlaylists(""));
            return Playlists(await GetAsync("/playlist", "page=" + page + "&type=new"));
        }

        public static async Task<ResultPage<Playlist>> SearchPlaylistsAsync(string q, string type, int page)
        {
            if (IsDemo) return DemoPage(page, DemoPlaylists(q));
            return Playlists(await GetAsync("/search", "q=" + Enc(q) + "&page=" + page + "&type=" + Enc(type)));
        }

        internal static async Task<ResultPage<Track>> SearchTracksAsync(string q, int page)
        {
            if (IsDemo) return DemoPage(page, DemoTracks(q));
            return Tracks(await GetAsync("/tracks/search", "q=" + Enc(q) + "&page=" + page));
        }

        internal static async Task<ResultPage<Track>> PlaylistTracksAsync(Playlist p)
        {
            if (p.IsCustom) return new ResultPage<Track>(Store.CustomTracks(p), false);
            if (p.Key.StartsWith("mock_", StringComparison.Ordinal)) return new ResultPage<Track>(DemoPlaylistTracks(p.Key), false);
            return Tracks(await GetAsync("/tracks", "listkey=" + Enc(p.Key) + "&quality=" + Enc(Store.Quality)));
        }

        /// <summary>Server-side resized image (plain HTTP, JPEG). Null when off or no image.</summary>
        public static string ImageUrl(string original, int size)
        {
            if (string.IsNullOrEmpty(original) || !Store.Thumbnails) return null;
            return Server + "/convert?url=" + Enc(original) + "&w=" + size + "&h=" + size;
        }

        // ------------------------------------------------------------------ http
        private static string Server
        {
            get { return Store.ServerUrl.Trim().TrimEnd('/'); }
        }

        private static async Task<JsonObject> GetAsync(string path, string query)
        {
            string url = Server + path + "?" + query + "&lang=" + Enc(Lang.Code) + "&service=" + Enc(Store.Service);
            using (HttpResponseMessage r = await http.GetAsync(new Uri(url)))
            {
                if (!r.IsSuccessStatusCode) throw new Exception("HTTP " + (int)r.StatusCode);
                string body = await r.Content.ReadAsStringAsync();
                JsonObject o;
                if (!JsonObject.TryParse(body, out o)) throw new Exception("Bad response from server");
                return o;
            }
        }

        private static ResultPage<Playlist> Playlists(JsonObject o)
        {
            List<Playlist> list = new List<Playlist>();
            foreach (JsonObject item in Items(o))
            {
                Playlist p = Playlist.FromJson(item);
                if (p != null && p.Key.Length > 0) list.Add(p);
            }
            return new ResultPage<Playlist>(list, Json.Str(o, "GetMore") == "yes");
        }

        private static ResultPage<Track> Tracks(JsonObject o)
        {
            List<Track> list = new List<Track>();
            foreach (JsonObject item in Items(o))
            {
                Track t = Track.FromJson(item);
                if (t != null) list.Add(t);
            }
            return new ResultPage<Track>(list, Json.Str(o, "GetMore") == "yes");
        }

        private static IEnumerable<JsonObject> Items(JsonObject o)
        {
            IJsonValue v;
            if (!o.TryGetValue("Items", out v) || v.ValueType != JsonValueType.Array) yield break;
            foreach (IJsonValue item in v.GetArray())
            {
                if (item.ValueType == JsonValueType.Object) yield return item.GetObject();
            }
        }

        private static string Enc(string s)
        {
            return Uri.EscapeDataString(s ?? "");
        }

        // ------------------------------------------------------------------ demo data (as in the J2ME MockData)
        private static readonly string[] DemoNames = { "Demo Mix One", "Demo Mix Two", "Demo Mix Three" };
        private const int DemoTracksPer = 5;

        private static ResultPage<T> DemoPage<T>(int page, List<T> all)
        {
            return new ResultPage<T>(page <= 1 ? all : new List<T>(), false);
        }

        private static List<Playlist> DemoPlaylists(string q)
        {
            string needle = (q ?? "").Trim().ToLowerInvariant();
            List<Playlist> list = new List<Playlist>();
            for (int i = 0; i < DemoNames.Length; i++)
            {
                if (needle.Length > 0 && DemoNames[i].ToLowerInvariant().IndexOf(needle, StringComparison.Ordinal) < 0) continue;
                Playlist p = new Playlist();
                p.Key = "mock_pl_" + i;
                p.Name = DemoNames[i];
                list.Add(p);
            }
            return list;
        }

        private static Track DemoTrack(int p, int t)
        {
            Track tr = new Track();
            tr.Key = "mock_t_" + p + "_" + t;
            tr.Name = "Demo Track " + (p * DemoTracksPer + t + 1);
            tr.Duration = 180 + t * 30;
            tr.Artist = "Demo Artist";
            return tr;
        }

        private static List<Track> DemoTracks(string q)
        {
            string needle = (q ?? "").Trim().ToLowerInvariant();
            List<Track> list = new List<Track>();
            for (int p = 0; p < DemoNames.Length; p++)
                for (int t = 0; t < DemoTracksPer; t++)
                {
                    Track tr = DemoTrack(p, t);
                    if (needle.Length == 0 || tr.Name.ToLowerInvariant().IndexOf(needle, StringComparison.Ordinal) >= 0) list.Add(tr);
                }
            return list;
        }

        private static List<Track> DemoPlaylistTracks(string key)
        {
            int idx = Math.Max(0, Array.IndexOf(new[] { "mock_pl_0", "mock_pl_1", "mock_pl_2" }, key));
            List<Track> list = new List<Track>();
            for (int t = 0; t < DemoTracksPer; t++) list.Add(DemoTrack(idx, t));
            return list;
        }
    }
}
