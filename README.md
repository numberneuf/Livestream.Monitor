# Livestream Monitor (Holodex / VTuber Edition)
A fast Direct2D Windows GUI to monitor livestreams from multiple platforms written in .NET.\
Supports **Holodex** (VTubers across Hololive, Nijisanji, VSpo, Phase Connect, Indies & more), **Twitch**, **YouTube**, and **Kick**.

Download: [Latest Release](https://github.com/numberneuf/Livestream.Monitor/releases/latest)\
[![v](https://img.shields.io/github/v/release/numberneuf/Livestream.Monitor?label=)](https://github.com/numberneuf/Livestream.Monitor/releases/latest)

Leverages [streamlink](https://streamlink.github.io/) to launch livestreams through your own video player (VLC, MPC-HC, mpv, etc.).\
You can install this on Win10/11 via cmd prompt or powershell `winget install Streamlink`

![image](https://github.com/user-attachments/assets/32f00e83-1760-455f-9346-1e167bf9e367)

## Pre-requisites
* Windows 10 or later
* The [.NET 10 Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/thank-you/runtime-10.0.15-windows-x64-installer), unless you use the standalone version
* [streamlink](https://github.com/streamlink/streamlink) installed and configured
* For **Holodex**: a free personal API key from your [Holodex Account Settings](https://holodex.net/login) (`X-APIKEY`)

Choose the release that fits your setup.

| Version | Release file | Download size | EXE size | Memory | Warm startup |
|---|---|---|---|---|---|
| Requires .NET 10 | `Livestream.Monitor.<version>.7z` | about 0.4 MB | 0.55 MB | ~115 MB | ~220 ms |
| Standalone | `Livestream.Monitor.<version>.win-standalone-x64.zip` | about 5 MB | 10.2 MB | ~80 MB | ~165 ms |

Startup is the time from process start to the first frame.\
Memory is the process working set 15 seconds after launch, after the first refresh.\
Figures are approximate for warm launches on one Windows PC monitoring about 380 channels.

The standalone version uses Native AOT and runs without an installed .NET runtime.

## Usage
1. Download the latest release and extract anywhere you want.
2. Run `Livestream.Monitor.exe`.
3. To monitor VTuber channels via **Holodex**, open **Settings → Holodex** and paste your API key from [Holodex Account Settings](https://holodex.net/login) (or let the app prompt you the first time you add/query a Holodex channel).
4. Add channels on **Holodex** by VTuber name (e.g. `Usada Pekora`), YouTube `@handle`, `UC...` channel ID, or `holodex.net/channel/...` / `youtube.com/...` URL.
5. If you already follow channels on Twitch, use **Import…** to import your Twitch follow list. (*)
6. Double-click on live channels (or upcoming waiting rooms) to open the stream!

(*) For Twitch and Holodex, you'll be prompted to authorize / enter an API key the first time you add or query if not yet configured.

### Updates

With version checks enabled, portable releases offer **Update and restart** when a newer release is available from [`numberneuf/Livestream.Monitor`](https://github.com/numberneuf/Livestream.Monitor/releases).
The application folder must be writable.

## Holodex & VTuber Features
* **First-Class Holodex Provider** powered by the [Holodex v2 API](https://docs.holodex.net/):
  * **Live & Upcoming Waiting Rooms**: Track currently live VTuber streams alongside scheduled waiting rooms (with live countdowns such as `in 1h 25m` in the Uptime column and a blue waiting-room status indicator). Stale abandoned waiting rooms are automatically filtered out.
  * **Flexible Channel Lookup**: Add channels by VTuber name (resolved via Holodex autocomplete), YouTube `@handle`, `UC...` channel ID, or channel URL.
  * **Top Streams Discovery**: Browse live & upcoming VTuber streams sorted by viewer count, filterable by **Organization** (`Hololive`, `Nijisanji`, `VSpo`, `Phase Connect`, `Independents`, etc.), **Topic** (`minecraft`, `singing`, `zatsudan`, etc.), and **Language** (`ja`, `en`, `id`, `ko`, `es`, etc.).
  * **VODs, Clips, Collabs & Upcoming Browser**: Switch between `videos` (past streams/uploads), `clips` (community clips/translations), `collabs` (streams mentioning the VTuber), and `upcoming` schedules in the VOD browser.
  * **VTuber Personalization**:
    * Choose between **English** or **native** VTuber channel names.
    * Optionally prefix stream topics with organization tags (e.g. `[Holo] minecraft`) in the Game column, with support for category/topic change notifications.
    * Toggle opening streams & VODs on `youtube.com` or directly in `holodex.net/watch/{id}`.
    * Includes a **Holodex** blue accent colour (`#2CB1FF`), used by default on fresh profiles.

## General Features
* Add your favourite livestreams to be monitored from **Holodex**, **Twitch**, **YouTube**, or **Kick**
  * Import your existing Twitch follow list via the Import button to get up and running quickly.
* View **Top Streams** for Holodex, Twitch, and Kick. Filter streams by language and category/org/topic.
* **VOD browser** to see previously recorded broadcasts, clips, collabs, and upcoming streams for supported platforms.
  * You don't have to be monitoring channels to view their VODs.
  * Click a VOD tile to launch it in your configured player. Right click to copy its URL or open it in your browser.
* Filter your channel list to find and manage streams quickly
* Notifications for streams coming online, popular event streams, and game/topic changes on followed streams
* Right click context menu for various options on livestream list and top streams tiles

**TIP**: You can configure what is considered a "popular stream" in the settings menu (cog icon on right of titlebar)

### Customizations

Tweak the app to your liking with some of the following settings:

* Custom FilePath/Args independently for stream/vod/chat for every platform via Settings or `settings.json` (launch app 1 time to create file)
* Configure Holodex API key, English/native name preference, organization badge display, upcoming stream horizon (hours), and Holodex/YouTube URL preference in **Settings → Holodex**
* Disable notifications for individual streams, popular streams, or everything
* Define preferred stream qualities and a fallback per platform under **Settings → Stream quality** (replaces `best` with `{qualities}` in Streamlink command args)
* Change your colour theme (including **Holodex** blue) using the theme selectors in Settings
* Copy to clipboard or open stream URLs directly in your browser from the right-click context menu

#### settings.json details
If you need to see the full FilePath + Args after replacement being launched, set `DebugMode` to true.

##### Platform configurations
All supported platforms (`Holodex`, `Twitch`, `Kick`, `YouTube`) have their own configuration sections for configuring their stream/vod/chat commands and platform-specific settings.

The `FilePath` entry allows both full paths and shortened paths, e.g. `C:\Program Files\Streamlink\bin\streamlink.exe` and `streamlink`, and works with anything you can launch via Win+R (Run).

Args support replacement tokens: all platforms support `{url}` and `{qualities}`, and Twitch additionally supports `{auth_token}` and `{client_id_header}`.

## Suggested streamlink configuration
1. Edit your streamlink [configuration file](https://streamlink.github.io/cli.html#configuration-file) and set your preferred video player
2. Change the number of threads when streaming HLS/HDS to 4
```
# Number of threads to use when streaming HLS streams
stream-segment-threads=4

twitch-low-latency
hls-live-edge=1
```

### FAQ

#### How do I get a Holodex API key?
1. Sign in at [https://holodex.net/login](https://holodex.net/login).
2. Under **Account Settings**, generate or copy your **API Key**.
3. Open Livestream Monitor → **Settings** (gear icon) → **Holodex**, paste the key into **Holodex API key**, and click **Save**.

#### How do I add YouTube or Holodex channels for livestream monitoring?
* **Holodex**: Enter a VTuber's name (`Usada Pekora`), YouTube handle (`@usadapekora`), YouTube channel ID (`UC1DCedRgGHBdm81E1llLhOQ`), or channel URL (`https://holodex.net/channel/UC...` or `https://www.youtube.com/@...`).
* **YouTube**: Use the channel handle (`@handle` from `https://www.youtube.com/@handle`).

#### How can I watch YouTube / Holodex VODs?

You can use MPC-HC (such as from [K-Lite Codec Pack](https://codecguide.com/download_kl.htm)) or `mpv` together with [yt-dlp](https://github.com/yt-dlp/yt-dlp/releases).\
`yt-dlp` just needs to be available from your `PATH` or dropped in the MPC-HC executable directory. You may also need `ffmpeg.exe` available for highest quality [according to the MPC-HC readme](https://github.com/clsid2/mpc-hc?tab=readme-ov-file#overview-of-features).

In Livestream Monitor go to **Settings → Holodex** (or **YouTube**) → **VOD command**. Set the file path to `mpc-hc64` (or `mpv`) and args to `{url}`:
```json
"VodCommand": {
  "FilePath": "mpc-hc64",
  "Args": "{url}",
  "CaptureStandardOutput": true,
  "CaptureErrorOutput": true
}
```

#### My `<platform>` auth token / API key is invalid, how can I fix this?

Update or clear your key in **Settings** (under **Holodex** or **Twitch**), or edit `settings.json` in the app's directory and relaunch.

## Attribution & License Notices

VTuber stream, schedule, organization, topic, clip, and channel metadata for the Holodex integration is powered by **[Holodex](https://holodex.net)** ([API Documentation](https://docs.holodex.net/)).

> The Holodex API and associated data are provided by [Holodex](https://holodex.net) under the Holodex Public License on an **"AS IS" BASIS, WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND**, either express or implied. This project is an independent fork and is not officially endorsed by Holodex, Cover Corp., ANYCOLOR Inc., or any VTuber agency.
