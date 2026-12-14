# MIDPlay for Windows Phone 8.1

A Windows Phone 8.1 port of [MIDPlay](https://github.com/phd051199/MIDPlay), the J2ME music
player, written the way Metro apps were meant to look: a Hub start screen, Pivots, lower-case page
titles, your phone's theme and accent colour, the app bar, a live tile and the system media controls.

Sister project: [MIDPlay for Android 2.3](https://github.com/LudiPitark/MIDPlay-Android).

## Features

- **Hub start screen**: menu, now playing, discover playlists, recent. Tap a section header to see all.
- **Service** (Settings): NCT, SoundCloud, YTMusic, Spotify via the MIDPlay server (address editable),
  or *Demo* for offline sample data with generated tunes.
- **Search**: one box, results in a playlists / albums / songs pivot, more pages load as you scroll.
- **Background playback** with the lock-screen / volume-overlay controls, plus hardware buttons on headsets.
- **Live tile** shows the song that's playing. **Pin playlists to Start** (press and hold a playlist).
- **Now playing**: seek bar, previous / play / next, shuffle, repeat (off / one / all), sleep timer.
- **Queue**: jump, remove, reorder, save as playlist.
- **Favorites and your own playlists**: create, rename, delete, reorder, add songs (press and hold a song).
- **Recent history**, **resume last session**.
- **Languages**: English, Vietnamese, Turkish, Polish, Hebrew (right-to-left), switched inside the app.

Not ported: the equalizer (Windows Phone 8.1 gives apps no audio-effects API) and custom theme
colours (the app follows the phone's light/dark theme and accent, as Metro intends).

## Build and install

Windows Phone 8.1 apps only build on Windows:

1. Install **Visual Studio 2015** with *Tools for Universal Windows Apps* → *Windows Phone 8.1 Tools*
   (Visual Studio 2013 Update 2+ also works; VS 2017 and later can't build Windows Phone 8.1).
2. Open `MIDPlay.sln`.
3. Pick **ARM** + **Device** for a phone (or **x86** + an *Emulator 8.1* image), then *Debug → Start*.

To install on a phone, it has to be developer-unlocked once with *Windows Phone Developer
Registration 8.1* (comes with the SDK). Then deploy from Visual Studio, or build an `.appx`
(*Project → Store → Create App Packages…*) and install it with *Windows Phone Application Deployment 8.1*.

## Layout

- `MIDPlay/` – the app (C#, XAML, Windows Runtime)
  - `Pages/` – Hub, Playlists, Tracks, Search, Favorites, Recent, NowPlaying, Queue, Settings
  - `Common/` – `Catalog` (server API + demo data), `Store` (settings, favorites, recent),
    `Player` (talks to the background task), `Lang` (translations from `Assets/langs`)
- `MIDPlay.BackgroundAudio/` – the background audio task: queue, shuffle/repeat, sleep timer,
  lock-screen controls, live tile, demo tone generator
- `Shared/` – the track model and the message protocol, compiled into both projects

## License

MIT, same as upstream.
