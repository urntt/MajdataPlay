# MajdataPlay

![license GPL-3.0](https://img.shields.io/badge/license-GPL--3.0-blue)
![GitHub Release](https://img.shields.io/github/v/release/TeamMajdata/MajdataPlay)
![Discord](https://badgen.net/discord/online-members/AcWgZN7j6K)
![Unity](https://img.shields.io/badge/Unity-6000.3.17f1-7e7e7e)

> [!NOTE]
> This software has no affair with the `big S four letter` company, please support the arcade whenever you can.

> [!IMPORTANT]
> The source code is GPL-3.0, but the mascot xxlb (小小蓝白) and its voice are **All Rights Reserved**. Read [License and asset rights](#license-and-asset-rights) before you fork, redistribute or reuse anything from this repository.

A Simai Player.

This project is based on [@LeZi9916](https://github.com/LeZi9916) 's DJAuto branch for [MajdataView](https://github.com/LingFeng-bbben/MajdataView).

Simai is a maimai chart description language developed by [Celeca](https://twitter.com/formiku39854)

## What's New in This Fork

This is a fork of [LingFeng-bbben/MajdataPlay](https://github.com/LingFeng-bbben/MajdataPlay) that adds a **falling mode** (notes fall along 8 lanes to a judge line) and a **landscape mode**. Builds are on the [Releases](https://github.com/urntt/MajdataPlay/releases) page: an unsigned iOS ipa and an Android APK.

### Falling mode

To turn it on: Settings → Falling → Play Style, choose "Falling".

- **Display**
  - The 8 lanes are centered and take up 85% of the screen width inside the safe area (the notch, rounded corners and home indicator are left out). On 4:3 screens they keep their old width; on 16:9 screens they grow from 70% to 85% of the screen, and on phones in landscape they are about 1.3 times as wide as before. The width is set when a game starts. The judge line spans the whole screen and the background fills it.
  - The game runs in landscape with the HUD in the corners: pause button at the top left (double-tap to pause), score at the top right, and below it the achievement rate counting down from 101%. Combo is at the top center, the song title at the bottom left, and the difficulty at the bottom right. The corner items keep their usual margin from the screen edges and move in only as far as the safe area needs (for example past the notch), following the device when it is turned around. They keep the same size on phones; only the pause menu is drawn larger there. The title and the difficulty stay in the gap below the judge line and shrink when it is small, as on phones in landscape.
  - After Resume in the pause menu, the three-second countdown replays the three seconds before the pause: the music rewinds and the notes not yet hit fall in from the top, without judging, and the countdown ends exactly where the game was paused, so the game goes on without a jump. Notes already hit before the pause are not shown again. Pausing in the first seconds of a song replays from where the music starts, after a short wait, so the countdown still lasts three seconds. Leaving the app during the countdown brings back the pause menu.
  - During the opening and closing transitions, everything outside the circle is covered.
- **Tap / Hold / Break**
  - Notes fall in the lane with the same number. Notes in the center C area fall between lanes 4 and 5, and either lane can hit them.
  - Each lane's judge range is the whole lane plus half a lane on each side. One press hits one note: the one closest to its judge time.
  - Mine Taps and mine stars only count as hit by a new press in their own lane near the judge line: sweeps, the neighbouring half lanes and Vertical Judge don't apply. A mine star is judged by its head only; its arrows are never judged.
- **Slides (stars)**
  - The original slide arrows are laid out along the path of the judge areas and fall with the notes (Slide Style "Falling", the default).
  - Judging works like a Drag: each arrow is a check point that is hit when a finger's horizontal position is within two and a half lanes of it on either side (five lanes in total), from 0.3 s before to 0.3 s after it reaches the judge line. The jump between 8 and 1 (the two ends of the lanes) is judged more leniently.
  - Two grades are worked out and the better one counts. By position: every point hit is Critical Perfect, first and last hit is Perfect, first hit plus any other is Great, any hit is Good, nothing hit is Miss. By share: with x points (first and last included) and y hits, y ≥ max(1, ⌊x⌋) is Critical Perfect, y ≥ max(1, ⌊0.75x⌋) Perfect, y ≥ max(1, ⌊0.5x⌋) Great, y ≥ max(1, ⌊0.25x⌋) Good, otherwise Miss. Connected slides are graded as one group.
  - The slide sound plays when the first check point that was hit reaches the judge line, so a finger resting where the star will pass doesn't play it early.
  - As in standard play, a slide's Perfect is shown as Critical Perfect unless **Detailed Slide Judgment** is on in Mods, so hitting only the first and last points shows Critical Perfect with it off and Perfect with it on.
  - Slide Style "Floating" adds a lighter second judge line 2.4 units above the judge line. Slide arrows arrive there, and only fingers above it play slides (with Vertical Judge off, only up to 2.4 units above it), so the fingers tapping below don't hit slides. Slide judgments are shown above that line. Star heads still fall to the judge line.
- **Floating Touch**
  - Touch notes hover above their lane, from low to high in the order A, D, E, B, C.
  - The hit range extends one extra lane on each side. A finger entering or resting in the range counts as a hit. A finger already resting there is judged at the exact judge time.
  - Mine Touches use the original judging: only pressing or sliding into the Touch itself (its own lane, about the size of the graphic) during the 150 ms before it sets it off. A finger already resting there doesn't.
- **Scores**: Falling mode scores are saved locally, separately from normal scores, and are not uploaded. When falling mode is the only mod on, the result screen saves the score as usual. Options that change the chart (Touch to Tap, Slide Tail to Flick set to Start or End, Slide Style set to Standard) count as mods in falling mode: scores are not saved while any of them is on. Options that only change the feel (Vertical Judge, Touch Vertical Judge, Sweep Taps, Break to Flick, Slide Style "Floating", and so on) don't affect saving.

#### Falling settings (Settings → Falling)

The falling-mode settings are in their own **Falling** category and are saved with the system settings on this device (system-settings.json, not synced with your online account), so nothing resets when the game restarts. Their descriptions no longer start with "Falling only", but they still only apply in falling mode. Settings from older versions carry over automatically.

| Setting | Description |
|---|---|
| Play Style | Standard or Falling. |
| Note Speed | How fast notes fall. The value means the same as Tap speed. |
| Vertical Judge | On: a press at any height in the right lane counts for Tap, Hold, Break and slides. Off: the press has to be near the judge line. |
| Touch Vertical Judge | Off by default. A floating Touch can be hit at any height in its range (its lane plus one on each side). Independent of Vertical Judge; mine Touches are not affected. |
| Sweep Taps | A held finger sliding into a lane also counts as a tap, so you can sweep fast staircases. |
| Protect Slide Fingers | On by default; only while Sweep Taps is on. A finger pressed on a star (on its head, or within one lane of where the star is at that moment) plays that star once it hits one of its check points: until the star (this part of connected slides) is judged or the finger lifts, the lanes it moves through are not swept. Each star protects only one finger at a time, the first one to hit it; if that finger lifts, the next star finger that keeps playing it takes over. Fingers pressed elsewhere that later slide into a star sweep as usual. Only one finger per lane is protected at a time (the earliest one). When off, every finger sweeps. |
| Slide Style | Standard, Falling (default) or Floating. Standard: stars play as in standard mode (star heads go back to the outer ring and are judged there, slides float in the middle of the screen, looking and judged as in standard play); scores are not saved. Falling: arrows fall along the lanes, see above. Floating: like Falling, with arrows arriving at a second judge line, see above. When updating from an older version, the slide style is reset to Falling once and the old Keep Slides Original switch is not carried over; later changes are kept. |
| Lane Dividers | Show the vertical lines between lanes. |
| Light Up Touched Lanes | Off by default; only works while Lane Dividers are shown. The lane under your finger lights up and follows your finger, whether or not Sweep Taps is on. |
| Follow Info Display | Off: use the HUD layout above. On: combo and other info follow the display settings. |
| Difficulty Color / Score Color | Color the difficulty (bottom right) and the score (top right) by grade. |
| Judge Line Color | Standard (white); Follow Achievement (gold at ≥100.5%, blue at ≥100%, otherwise white); or Follow Judgment (gold for AP, purple for Great, green for Good, white for Miss). With Slide Style "Floating", the second judge line has the same color, lighter. |

#### Mods in falling mode (Settings → Mod)

Break to Flick, Slide Tail to Flick and Touch to Tap have moved to the **Mod** category, after the other mods. They still only apply in falling mode. Like every mod, they are saved with your settings only while Debug → Save Mod Settings is on; otherwise they reset when the game restarts. Values from older versions carry over.

| Mod | In falling mode |
|---|---|
| Break to Flick | A Break is judged only when you flick on the lane. Doesn't affect saving. |
| Slide Tail to Flick | Off (default), Start or End. Slide arrows are replaced by one red Flick, hit by flicking on its lane, graded by Tap timing (±0.15 s) and counted toward Fast/Late. Start: it reaches the judge line in the lane where the slide starts, at the moment it starts moving. End: it reaches the judge line in the lane where the slide ends, at the moment the star arrives (for connected slides, the end of the last part; for Wifi slides, the end of the middle path). No effect when Slide Style is Standard. Scores are not saved unless it is Off. Older "on" becomes Start. |
| Touch to Tap | Touch and TouchHold notes become Tap and Hold notes falling in their lane. Scores are not saved while this is on. |
| Note Mask | A rectangular mask over the lanes instead of the circle: Outer hides the upper part, so notes appear only shortly before the judge line; Inner hides a band above the judge line, so notes disappear before they arrive. The covered share matches the circular masks. |
| Remove Slides | The falling arrows are not drawn; slides are still judged. With Slide Tail to Flick, the Flick is still shown. |
| Auto Play | Also hits the Flick of Slide Tail to Flick, and lanes light up where Auto Play presses. DJ Auto plays like normal Auto Play. |
| All Touch | Works; together with Touch to Tap, every note becomes a Tap again. |
| Slides With No Head | No effect in falling mode. |
| Playback speed, judge style, Detailed Slide Judgment, All Break, All EX, buttons for Touch | Work as in standard play. The progress bar follows the actual playback speed. |

### Landscape mode

Settings → Rendering Settings → Screen Orientation, choose "Landscape". Every page is shown in landscape: the main screen is centered, the sub screen is shrunk into the top left corner, and the rest is covered.

### Scores

Scores are shared from the share button on the touch song list (see below). Like the original game, scores are stored by the content hash of each difficulty; falling-mode scores of older versions move along when the song list is loaded. Settings → Backup holds the backups:

| Setting | Description |
|---|---|
| Export Backup | Exports every standard and falling score to the `ScoreBackups` folder (Files app on iOS, `Documents/MajdataPlay/ScoreBackups` on Android). Export Backup and Import Backup show "Done" or "Failed" for a few seconds, then return to "Press +". |
| Backup File / Import Backup | Pick a file in `ScoreBackups` and import it. Scores are merged: for each chart the better achievement, DX score and FC/AP are kept, the newer play keeps its details, and the larger play count is kept. Backups store each score by the content hash of its difficulty. Backups from older versions and older score JSON files store the chart hash and difficulty instead; they are matched to the charts in your song list when imported, and scores of charts that are not there are skipped. |

The share dialog has these options, saved with your settings (also when you cancel):

| Option | Description |
|---|---|
| Share Range | Best, All, or Selected (the charts you picked). Each difficulty of a song is its own entry. A single chart is shared from its detail page. |
| Share Count | How many to share for Best (5–200, default 50); hold "−" / "+" to change it quickly. |
| Share Sort Order | How Best and All are sorted: difficulty level (e.g. 14+ > 14 > 13+; same level: Re:MASTER > MASTER > …), achievement and DX score, compared in any of the 6 possible orders, all from high to low (default: level → achievement → DX). Best is sorted first, then the top ones are taken. |
| Selected Charts Order | Order of the selected charts: the order you picked them in (default), or the Share Sort Order. |
| Share Format | Image, Text, Spreadsheet (CSV) or Data (JSON). The image shows your avatar and nickname at the top left (from the logged-in account, otherwise "Guest") and "Best X" or "All N" with the date at the top right, then score cards with cover art, achievement, grade, FC/AP, DX score and play count ("3 PC"), up to 50 per image. Text, CSV and JSON carry the same header (nickname, Best X / All N, date) and DX score and play count for every entry; files are named like `Nickname-Best50-2026-11-01.csv`. |
| Score Set | Follow Play Style (default), Standard or Falling. |

### Chart import and export

On the touch song list (Interface Style "Touch"):

- **Import Charts** (bottom of the sidebar) takes archives and folders and tells what they hold by their content, not by their names:
  - iOS: one system picker for any file and for folders. You can also share a `.zip`, `.adx` or `.pez` to MajdataPlay ("Open in").
  - Android: choose "Pick a file" or "Pick a folder".
  - Computers: the files and folders in the `ChartImports` folder next to the chart folder, newest first; tap one to import it, or "Open folder" to put new ones there.
- What is recognised:
  - Any ZIP archive, whatever its extension (`.zip`, `.adx`, `.pez`, or a wrong one). Archives inside it (a pack of `.adx` files) are unpacked too, up to three levels. File names that Windows tools stored as GBK or Shift-JIS are read correctly.
  - Folders at any depth: a folder holding `maidata.txt` (any case, or another text file that is a simai chart, such as `maidata.txt.txt`) is a simai chart; a folder holding `info.yml` / `info.txt` or an RPE / PhiEdit (PEC) chart is a Phira chart. macOS metadata (`__MACOSX`, `._*`, `.DS_Store`) is skipped.
  - A chart in the archive or folder itself, or one level down, goes to the "Import" category; a chart deeper down goes to the category named after its parent folder, unless that folder only wraps the one chart.
- The files are renamed to what the game reads, so covers and videos show up:
  - the music becomes `track.mp3` / `.ogg` / `.opus` / `.wav` / `.aac` after its real format (any name: `song.ogg`, `BGM.MP3`, ...);
  - the cover becomes `bg.jpg` or `bg.png` (`cover.jpg`, `Jacket.PNG`, a WebP, ...);
  - a video becomes `pv.*`;
  - chart text saved as GBK, Shift-JIS or UTF-16 is converted to UTF-8.
- Phira charts (RPE or PEC, including PEC stored under a `.json` name) are converted to simai with [Universal Rhythm Chart](https://github.com/urntt/universal-rhythm-chart) (URC), following Phira's rules for `info.yml`, the older `info.txt` and the `offset`. Official Phigros and binary (PBC) charts cannot be converted yet.
- The loading screen shows each step and then the result. On the touch song list, an "Import result" dialog lists what was imported, why anything failed (for example a RAR archive, a chart without music, music in M4A or FLAC, which the game does not play), and which files were renamed.
- **Export** (button left of Play on the detail page of a local chart) offers three formats, then opens the share sheet (on computers, the folder of the file):
  - ZIP: the whole chart folder;
  - ADX: `maidata.txt`, the track, the cover and the video, for AstroDX;
  - PEZ: the difficulty shown on the detail page, converted to a Phira chart with URC. Large charts take tens of seconds. When the chart has no cover, a plain placeholder illustration is used.

  Online charts cannot be exported, because their files in the cache may be incomplete.
- The `.pez` conversion runs URC's own code in the game (a JavaScript bundle run by [Jint](https://github.com/sebastienros/jint)), with the same results as `urc convert`. What the conversion drops or approximates is written to the log. See [Tools/Urc/README.md](Tools/Urc/README.md) for how the bundle is built.

### Other

- **Touch interface**: Settings → General Settings → Interface Style, choose "Touch" (default is "Standard", the original song select with its cover carousel). A touch-friendly song list:
  - Categories take the left quarter of the screen; on the right, one song card per row with the cover, title (scrolls when too long), artist and charter, length and BPM (plus plays, likes and comments for online charts; length and BPM show for online charts already downloaded, from playing or opening their details, because each download counts as a play on the server; a song without the global difficulty uses its highest one), difficulty tags with full names and each difficulty's achievement underneath, a heart to favorite, and the best score with a colored grade, FC/AP, DX score and "X PC · last played".
  - The top bar reads "Cover  −  difficulty  +  Settings" on the left, with your nickname and avatar on the right ("Guest" when not logged in). "−" / "+" switch the global difficulty without losing your scroll position; a draggable scrollbar on the right. Difficulty and pages wrap around at either end.
  - At the bottom, a floating pager sits between a magnifier and a share button. Tap the magnifier to expand a search bar (the keyboard opens); search with the keyboard's return key or by tapping the magnifier again, which also folds the bar back; "×" clears the search. While a search filters the list, the folded magnifier turns blue. While the on-screen keyboard is up, the whole floating row moves above it (or to the top of the list when there is no room), and the system input bar is hidden.
  - The share button opens the share dialog (options above), with "Cancel" and "Share". With Share Range set to Selected, the dialog reads "Tap the difficulties to share (N selected)" with a button on the right, "Start Picking" while nothing is picked and "Edit Picks" afterwards: it enters selection mode, where tapping difficulty tags picks or unpicks those charts (every tag shows "+" when not picked and "−" with the difficulty color when picked). Picks are kept across pages and categories and saved with your settings. A floating bar shows "N selected · Select all · Clear · Done". "Select all" picks every difficulty you have played of the songs listed in the current category (only the search results while searching), judged by the Score Set of the share options; once all of them are picked it reads "Deselect all" and unpicks just those, and it is faded when none of the listed songs has been played. "Done" keeps your picks, leaves selection mode and brings the dialog back. Outside selection mode the tags look as usual.
  - The detail page shows the same "Cover  −  difficulty  +  Settings" controls next to "Back" and your nickname and avatar at the top right; there "−" / "+" only cycle through the difficulties this song has, without changing the global difficulty. Opening settings from the detail page brings you back to it. Songs per page is a setting (Display Settings → Songs per List Page, default 20).
  - Tap a card for chart details: big cover with a heart, share/export buttons and an info card on the left; title, difficulty bar (each difficulty's achievement underneath, as on the cards), score card (achievement, grade, FC/AP, then DX score with stars and a gold progress bar like the result screen, then plays and the last play date), chart radar and note density on the right; "Back" at the top left and two floating icon buttons (120 units, at most 12% of the screen height, as far from the bottom of the screen as from the right edge) at the bottom right: ▶ (Play); left of it, for online charts while you are logged in to a server that requires logging in, a speech bubble (Feedback); and left of those, for local charts, an export button (see [Chart import and export](#chart-import-and-export)). Feedback opens a dialog that loads your current vote, where you can like or dislike (tap again to take the vote back) and post a comment; "Submit" sends it, then the like and comment counts are refreshed. While you type the comment, the dialog moves above the on-screen keyboard. Opening and closing details slides and fades, and the preview and background music fade in and out.
  - Pressing Play shows a new loading screen (cover, difficulty, title, artist and charter, best score and loading progress) that fades out as the game opens. After playing a chart started from its detail page, you come back to that detail page, with the list where you left it.
  - Scene changes to and from the touch screens (song list, settings and result, including finishing a song, Continue on the result screen, leaving a song from the pause menu, refreshing or importing charts and logging in) use a light page in the color of the touch screens instead of the original loading screen: a touch screen fades into it, and the game or an original screen fades into it with the transition. The transition's loading text is shown on it, with a loading bar during longer waits. Play Again on the result screen and quick retry in the game (normal play only) show the loading screen of the song list. With Interface Style "Standard", transitions are unchanged.
  - The category sidebar starts with a title bar (app icon, "MajdataPlay", "urntt edition"); tap the icon to open this repository on GitHub. All cover art has rounded, outlined corners, including the share image.
  - At the bottom of the sidebar (inside the drawer on narrow screens): "Import Charts" (see [Chart import and export](#chart-import-and-export)) and "Refresh Charts", which rescans the local and online charts and comes back to the same category and page.
- **Re:MASTER color**: Re:MASTER is now pink (`#EE5DB0`) on the touch screens and the share image, so it stands apart from MASTER. UTAGE keeps its color.
- **Phones**: the touch screens (song list, details, settings, result and loading screen) are scaled by the physical screen size: the short side of the screen holds at most 250 units per inch (at least 600 units), so text and buttons on phones are about 1.7 times larger than before, while tablets and computers stay as they were. Content stays inside the safe area while backgrounds fill the screen.
  - **Narrow screens** (phones in portrait): the category sidebar of the song list and the settings becomes a drawer opened by a "Categories" button at the top left and closed after picking; only the avatar is shown at the top right; song cards have two rows (small cover, title, credits, info and best score, then the difficulty tags across the card); the selection bar stacks above the pager and the search bar covers the floating row while open; the detail page is a single column (cover, share and export, title and difficulties, score card, info card, radar, note density) with the top controls on a second row; option values in settings get narrower; dialogs shrink to fit.
  - **Short screens** (phones in landscape): the sidebar is 25% of the width, between 260 and 360 units; song cards are lower; covers on the detail and result pages are limited by the screen height; the icon buttons are at most 12% of the screen height.
- **New settings and result screens** (only when Interface Style is "Touch"):
  - **Settings**: categories on the left (chart settings first, with the current song's title), one card per option on the right with its name, the full description and the value between "−" and "+" (hold to repeat). "Calibrate" and "Done" at the top right. Cabinet buttons still work: A2/A7 switch categories, A3/A6 select options, the touch sensors change values, A4/A5 leave and A1 opens calibration. Tap the "Render Quality" card 10 times (or press A8 10 times on it) to unlock custom rendering.
  - **Result**: your nickname and avatar at the top right; rounded cover with a favorite heart, difficulty, title, artist and charter; an upload button for online charts; the achievement rolls up next to its grade and FC/AP, compared with your previous best; DX score with stars; a judgement table per note type (TAP, HOLD, SLIDE, TOUCH, BREAK and total); FAST/LATE, average offset and the timing distribution. Icon buttons (120 units, at most 12% of the screen height, as far from the bottom of the screen as from the right edge) at the bottom right, from left to right: Feedback (speech bubble, shown once the server confirms you can rate the chart; opens the same feedback dialog as the detail page), Share (shares this play as image, text, CSV or JSON), Play Again (↻) and Continue (→). Continue, Play Again and Feedback stay faded until the score and, when the game was recorded, the recording are saved; the recording status is shown above these buttons. On the first play of a chart you can rate, Continue opens the feedback dialog first, with "Skip" and "Submit"; both then leave the results. The cabinet buttons (A4, B4/E4) still open the original feedback panel. Play Again plays the same chart again with the loading screen of the song list; after that play, Continue still brings you back to the detail page you started from. The difficulty tag is as wide as the cover. "Classic view" switches back to the original result screen for this result. Dan and practice keep the original screen.
  - "Cover" switches back to the carousel for this visit.
- **Recording**: the video size follows the screen when each recording starts, so falling mode and landscape mode are recorded in landscape.
- **Instant Song Preview**: Settings → General Settings, off by default. When on, switching songs on the song list plays the new preview right away instead of returning to the background music in between.
- **Save Mod Settings**: Settings → Debug. When on, Mod settings are saved with the system settings and don't reset when the game restarts.
- **Where the fork's settings are stored**: the Falling, Backup and saved Mod settings, Interface Style, Songs per List Page, Instant Song Preview and Screen Orientation are stored in system-settings.json on this device only. They are not synced with your online account, so playing the official version with the same account cannot reset them. Settings from older versions of this fork move there automatically.
- **App icon**: now wears a pink U-shaped hairclip.
- **Packaging**
  - `Tools/iOS/build_unsigned_ipa.sh` builds an unsigned ipa on a Mac with one command.
  - GitHub Actions: a commit message containing `[ipa]` builds the iOS ipa, `[apk]` builds the Android APK, and `[release]` builds both and publishes a release.
  - The Release workflow can also be started by hand with `ios_run_id` and `android_run_id`, the numbers of earlier build runs: that platform is not built again and the release uses the files of that run, for example when GitHub has no macOS machine free. The earlier run must have been built from the same code, apart from `.github` and the Markdown docs at the top level and under `Tools`, or nothing is published.
  - See [Tools/iOS/README.md](Tools/iOS/README.md) for details.
- **Android APK**: the package name is `com.<repository owner>.majdataplay`, so it installs alongside the official build. It uses the same chart folder as the official build (`/sdcard/Documents/MajdataPlay`).
  - With `ANDROID_KEYSTORE_BASE64`, `ANDROID_KEYSTORE_PASS`, `ANDROID_KEYALIAS_NAME` and `ANDROID_KEYALIAS_PASS` set in the repository secrets, every build uses the same signing key and can update in place.
  - Without them, each build uses a temporary key, so uninstall the old version before updating. Uninstalling deletes the scores and favorites on the device, so export the scores first (Settings → Backup → Export Backup) and import them afterwards; charts and backups in `Documents/MajdataPlay` stay.

## Supported platforms

- Windows
- [Linux](https://docs.majdata.net/en/majdataplay/install#linux) (Partially Supported)
- macOS
- Android
- iOS

> [!Note]
> On macOS, only the DAO device is tested and fully supported. Other devices are untested.

## Installation

See the [installation guide](https://docs.majdata.net/en/majdataplay/install) for stable and nightly builds, supported platforms and setup instructions.

## Documentation

The [Majdata documentation](https://docs.majdata.net) covers installation, configuration, charts, skins, recording, online services, judgment details and development guides.

## Development

MajdataPlay is a Unity project. Do not open or build it with dotnet, Visual Studio solution files, or other .NET build tools. See the [build guide](https://docs.majdata.net/en/majdataplay/development/build) for the required Unity version, Git submodules and platform build steps.

## Releases

[Stable](https://github.com/TeamMajdata/MajdataPlay/releases/latest) | [Nightly](https://github.com/TeamMajdata/MajdataPlay/releases/tag/nightly)

## Reporting Problems

Feel free if you wanna participate in coding or testing!!

Please report problems to [issues page](https://github.com/TeamMajdata/MajdataPlay/issues).

The log files should be in `Logs/`

## License and asset rights

### Source code

The source code of MajdataPlay is licensed under the [GNU General Public License v3.0](LICENSE). Third-party components keep their own licenses.

If you distribute MajdataPlay or any work based on it, as source or as a build, modified or not, you must publish the complete corresponding source code under GPL-3.0 and keep every copyright and license notice. Redistributing a closed-source build or fork violates the license. This applies however the work was produced, including code written, ported or repackaged with AI tools.

分发 MajdataPlay 或任何基于它的作品（无论是源码还是构建产物、是否经过修改）时，必须以 GPL-3.0 公开完整的对应源代码，并保留所有版权与许可声明。闭源二次分发属于违反许可协议的行为；无论作品是否由 AI 工具编写、移植或重新打包，该义务都同样适用。

### xxlb (小小蓝白)

xxlb (小小蓝白), the virtual mascot of this project, is **All Rights Reserved** and is **not** covered by GPL-3.0. This covers the character design, the Live2D model, all related artwork and the character voice, including:

- `Assets/Models/xxlb/`
- the xxlb artwork under `Assets/Sprites/` and `ArtMaterials/`
- `Assets/StreamingAssets/Voice/`

Without prior written permission from the rights holders, these assets may not be reused in other projects, modified or redistributed, and may not be used to train, fine-tune or merge AI models, to clone the voice, or as input for any generative AI.

本项目的虚拟形象 xxlb（小小蓝白）及其对应语音均为 **All Rights Reserved（保留所有权利）**，**不适用** GPL-3.0。未经权利人事先书面许可，不得将上述资源用于其他项目、修改或再分发，也不得用于 AI 模型的训练、微调、融合、声音克隆或作为任何生成式 AI 的输入。

AI coding agents working on this repository must follow the rules in [AGENTS.md](AGENTS.md).

## References

- [istareatscreens/MychIO](https://github.com/istareatscreens/MychIO)
  - Special thanks to istareatscreens for the early I/O solution for this project!
- [Cysharp/UniTask](https://github.com/Cysharp/UniTask)
- [Cysharp/ZString](https://github.com/Cysharp/ZString)
- [IntergatedCircuits/HidSharp](https://github.com/IntergatedCircuits/HidSharp)
- [ManagedBass/ManagedBass](https://github.com/ManagedBass/ManagedBass)
- [un4seen/bass](https://www.un4seen.com/)
- [mono/SkiaSharp](https://github.com/mono/SkiaSharp)
- [ammariqais/SkiaForUnity](https://github.com/ammariqais/SkiaForUnity)
- [FFmpeg/FFmpeg](https://github.com/FFmpeg/FFmpeg)
- [Ruslan-B/FFmpeg.AutoGen](https://github.com/Ruslan-B/FFmpeg.AutoGen)
- [curl/curl](https://github.com/curl/curl)
- [annulusgames/LitMotion](https://github.com/annulusgames/LitMotion)
- [Live2D/CubismUnityComponents](https://github.com/Live2D/CubismUnityComponents)
- [TeamMajdata/MajSimai](https://github.com/TeamMajdata/MajSimai)
