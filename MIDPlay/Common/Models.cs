using System;
using MIDPlay.Shared;
using Windows.Data.Json;

namespace MIDPlay.Common
{
    /// <summary>A playlist / album, in the server's JSON shape (ListKey, Name, Image, Singer, Id).</summary>
    public sealed class Playlist
    {
        public string Key { get; set; }
        public string Name { get; set; }
        public string Image { get; set; }
        public string Artist { get; set; }
        public long Id { get; set; }

        public Playlist()
        {
            Key = Name = Image = Artist = "";
            Id = DateTime.UtcNow.Ticks;
        }

        public bool IsCustom
        {
            get { return Key.StartsWith("custom_", StringComparison.Ordinal); }
        }

        /// <summary>Cover through the server's resizer (or null). Bound by list templates.</summary>
        public string Thumb
        {
            get { return Catalog.ImageUrl(Image, 96); }
        }

        public string Subtitle
        {
            get { return IsCustom ? Lang.T("details.custom") : Artist; }
        }

        public static Playlist FromJson(JsonObject j)
        {
            if (j == null) return null;
            Playlist p = new Playlist();
            p.Key = Json.Str(j, "ListKey");
            p.Name = Json.Str(j, "Name");
            p.Image = Json.Str(j, "Image");
            p.Artist = Json.Str(j, "Singer");
            double id = Json.Num(j, "Id");
            if (id != 0) p.Id = (long)id;
            return p;
        }

        public JsonObject ToJson()
        {
            JsonObject j = new JsonObject();
            j["ListKey"] = JsonValue.CreateStringValue(Key);
            j["Name"] = JsonValue.CreateStringValue(Name);
            j["Image"] = JsonValue.CreateStringValue(Image);
            j["Singer"] = JsonValue.CreateStringValue(Artist);
            j["Id"] = JsonValue.CreateNumberValue(Id);
            return j;
        }
    }

    /// <summary>A list row for a track (adds display helpers and the "now playing" marker).</summary>
    public sealed class TrackItem
    {
        internal Track Track { get; private set; }

        internal TrackItem(Track t)
        {
            Track = t;
        }

        public string Name
        {
            get { return Track.Name; }
        }

        public string Subtitle
        {
            get
            {
                string a = Track.Artist.Trim().Length > 0 ? Track.Artist : Lang.T("details.unknown_artist");
                return Track.Duration > 0 ? a + "  ·  " + Ui.Time(Track.Duration * 1000) : a;
            }
        }

        public string Thumb
        {
            get { return Catalog.ImageUrl(Track.Image, 96); }
        }
    }

    /// <summary>Recent history entry: a track or an opened playlist.</summary>
    public sealed class RecentItem
    {
        internal Track Track { get; private set; }
        public Playlist Folder { get; private set; }

        internal RecentItem(Track t, Playlist p)
        {
            Track = t;
            Folder = p;
        }

        public string Name
        {
            get { return Track != null ? Track.Name : Folder.Name; }
        }

        public string Subtitle
        {
            get { return Track != null ? Track.Artist : Lang.T("media.playlist"); }
        }

        public string Thumb
        {
            get { return Catalog.ImageUrl(Track != null ? Track.Image : Folder.Image, 96); }
        }

        public string Glyph
        {
            get { return Track != null ? "♫" : "☰"; }
        }

        internal string Id
        {
            get { return Track != null ? "t:" + Track.Id : "p:" + Folder.Key; }
        }

        internal static RecentItem FromJson(JsonObject j)
        {
            IJsonValue v;
            if (j.TryGetValue("Track", out v) && v.ValueType == JsonValueType.Object)
                return new RecentItem(Track.FromJson(v.GetObject()), null);
            if (j.TryGetValue("Folder", out v) && v.ValueType == JsonValueType.Object)
                return new RecentItem(null, Playlist.FromJson(v.GetObject()));
            return null;
        }

        internal JsonObject ToJson()
        {
            JsonObject j = new JsonObject();
            if (Track != null) j["Track"] = Track.ToJson();
            else j["Folder"] = Folder.ToJson();
            return j;
        }
    }

    /// <summary>Main-menu entry on the hub.</summary>
    public sealed class MenuEntry
    {
        public string Key { get; set; }
        public string Title { get; set; }
        public string Glyph { get; set; }
    }
}
