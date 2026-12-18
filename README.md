# Moment Capsule

**Press a key when something feels wrong. Get the last 8 seconds as a folder.**

![Unity 6000.0+](https://img.shields.io/badge/Unity-6000.0%2B-222?logo=unity)
![MIT](https://img.shields.io/badge/license-MIT-blue)

<p align="center">
  <img src="Documentation~/images/moment.gif" alt="Ten seconds of a play session replayed from the frames a capsule kept" width="400">
</p>

Moment Capsule is a Unity package for people who build games with coding agents. You feel a bug
while playing, and by the time you have stopped, described it and found the right log, the detail
is gone. One key press keeps it: what the screen showed, what your numbers were and what you
thought, in one folder you hand to your agent instead of an explanation.

- **No code to start.** Install it, enter Play mode, press F9.
- **Always running.** It keeps the last seconds of frames and data all session, so the key press
  comes after the moment, not before it.
- **Your words stay attached.** Type a note on the whole moment, or on the exact frames where it
  went wrong.
- **The evidence comes along.** Every capsule carries the console messages and the duration of
  every frame in its window, plus any per-tick data your game adds.
- **Made for agents.** A one-page brief to read first, a contact sheet to look at, plain CSVs, a
  JSON index, and two read-only commands to find them.
- **Out of the picture.** The only feedback is an editor notification over the Game view, so
  nothing of the tool lands in a captured frame.

![A contact sheet: twenty frames of a play session, each labelled with its time, the frame at the key press outlined](Documentation~/images/contact-sheet.jpg)

<sub>The contact sheet of a real capsule, the same ten seconds as the animation above. Each cell is
labelled in seconds from the key press; the outlined cell is the press.</sub>

## Install

Package Manager, `+`, "Add package from git URL":

```
https://github.com/newmca/moment-capsule.git
```

or add this line to the `dependencies` of `Packages/manifest.json`:

```json
"com.newmca.moment-capsule": "https://github.com/newmca/moment-capsule.git"
```

Unity 6000.0 or later, with the Input System or the legacy input manager.

## Quick start

1. Enter Play mode. The capsule starts by itself in the editor and in development builds.
2. When something happens, press **F9**. "Moment marked" shows over the Game view. Keep playing;
   press as often as you like.
3. Leave Play mode. The panel opens with the frames of each moment, waiting for your note.
4. Click "Copy for agent" and paste it to your agent: the folder, and what to read first.

The key, the window before and after the press, and the frame rate are in the panel's settings.

## The panel

`Window > Moment Capsule` lists the moments newest first. A moment without a note is marked as
waiting.

![The panel: a moment with its contact sheet, a note on the whole moment and every kept frame](Documentation~/images/panel.jpg)

Open a moment to see every kept frame. Click one frame, shift-click another, and "Add note" gives
that stretch its own text. Selecting a stretch note outlines its frames.

![The panel scrolled to the stretch notes: seven frames outlined, with the note that belongs to them](Documentation~/images/stretch-notes.jpg)

Notes save when the field loses focus. The panel opens after Play mode when the session saved a
moment; a toggle in its settings turns that off.

## What is in a capsule

One folder per moment, named by UTC time:

```
20261218T143550Z_01/
├── moment.json     what, when, the notes, and an index of every other file
├── moment.md       the same index as a short brief for an agent: notes, frames per note, files
├── sheet.png       contact sheet: up to 20 frames, each labelled in seconds from the press
├── log.csv         console messages in the window: t, type, message, first line of the stack
├── frametimes.csv  the duration of every rendered frame in the window: t, dt_ms
├── telemetry.csv   your own data, one row per tick (when your game adds a track)
└── frames/
    ├── f_-08.00.jpg
    ├── ...
    └── f_+01.50.jpg  every kept frame, named by seconds from the press
```

`moment.json`, shortened:

```json
{
    "schema": 1,
    "id": "20261218T143550Z_01",
    "createdUtc": "2026-12-18T14:35:50Z",
    "pressTime": 47.5,
    "windowStart": 39.5,
    "windowEnd": 49.5,
    "note": "Braked late into turn 3 and the rear stepped out.",
    "notes": [
        { "from": -2.03, "to": -0.28, "text": "It lets go here, before I touch the steering." }
    ],
    "info": [ { "key": "scene", "value": "Harbour" } ],
    "tracks": [
        { "file": "telemetry.csv", "rows": 945, "summary": "" },
        { "file": "frametimes.csv", "rows": 2600, "summary": "2600 frames, median 16.7 ms, slowest 50.2 ms at -1.93 s" }
    ],
    "frames": [ { "file": "frames/f_-08.00.jpg", "t": -8.0 } ],
    "sheets": [ { "file": "sheet.png", "columns": 4, "cellWidth": 384, "cellHeight": 216 } ]
}
```

`pressTime`, `windowStart` and `windowEnd` are on your game clock; a press early in a session has
a shorter window. A track's `summary` is one line the track gives about its rows; a track you add
reports none. `from` and `to` of a stretch note are seconds from the press. A folder is written
under a `.incomplete` name and renamed when finished, and notes are rewritten through a temporary
file, so a crash never leaves a half-written index.

## For agents

Every capsule has a `moment.md`, a one-page brief written for whoever opens the folder cold:

```markdown
# Moment 20261218T143550Z_01

- Created: 2026-12-18T14:35:50Z (UTC)
- Window: 8 s before the press, 2 s after
- Kept: -8.00 s to +2.00 s around the press

## Note on the whole moment

Braked late into turn 3 and the rear stepped out.

## Stretch notes

Times are seconds from the press; negative is before it.

### -2.03 s .. -0.28 s

It lets go here, before I touch the steering.

Frames: `frames/f_-02.00.jpg`, `frames/f_-01.75.jpg`, `frames/f_-01.50.jpg`, ...

## Files

- `sheet.png`: contact sheet of the kept frames, each labelled in seconds from the press. Look at this first.
- `telemetry.csv`: 945 rows
- `log.csv`: 3 rows (1 error, 0 warnings, 3 messages)
- `frametimes.csv`: 598 rows (598 frames, median 16.7 ms, slowest 50.2 ms at -1.93 s)
- 40 frames, from `frames/f_-08.00.jpg` to `frames/f_+01.75.jpg`
```

With the optional Unity Pipeline package (`com.unity.pipeline` 1.0.0 or later) installed, two
read-only commands find the moments:

```
unity command moment list [--limit n]   id, creation time, note, stretch note count, folder
unity command moment get [--id <id>]    the index with every file path made absolute; the newest moment without an id
```

Without Pipeline the commands are not compiled and everything else works; the folders are plain
files either way. A line for your agent's instructions:

> A saved moment is a folder under the moments folder. Read `moment.md` first, look at `sheet.png`
> before any single frame, and use the stretch notes' `from` and `to` to find the rows of
> `telemetry.csv` they are about.

`moment.md` lists the notes, the frames inside each stretch note, every file with its row count and
summary, and the index's `info` pairs; it names files relative to the folder. "Copy for agent" in
the panel copies the folder path and one line telling the agent to read `moment.md` and `sheet.png`.

## Add your own data and key

Frames and notes need no code. To put your own numbers in each capsule, add a track. This made-up
racing game adds one row per physics step, writes to its own folder and saves a moment on its own
key. The capsule announces itself as it is created, so the game needs no startup order of its own:

```csharp
using System.IO;
using MomentCapsule;
using UnityEngine;

struct CarSample { public double Time; public float Speed; }

static class CarMoments
{
    static SampleTrack<CarSample> _track;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Listen() => MomentCapsuleBehaviour.Created += Configure;

    static void Configure(MomentCapsuleBehaviour capsule)
    {
        capsule.Settings.OutputDirectory = "Captures/moments";
        capsule.SetHotkey("");   // the game presses for itself, below
        _track = new SampleTrack<CarSample>("telemetry.csv", 2000,
            w => w.Write("t,speed\n"),
            (TextWriter w, in CarSample s) => w.Write($"{s.Time:F3},{s.Speed:F2}\n"));
        capsule.Recorder.AddTrack(_track);
        capsule.Recorder.AddInfo("scene", () => UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
    }

    // Call from the game's physics step and from its own input.
    public static void Sample(float speed) =>
        _track?.Append(Time.timeAsDouble, new CarSample { Time = Time.timeAsDouble, Speed = speed });

    public static void Press()
    {
        MomentCapsuleBehaviour capsule = MomentCapsuleBehaviour.GetOrCreate();
        capsule.Recorder.Request(capsule.Clock());
    }
}
```

- The track holds the newest 2000 rows; size it for the longest window at your tick rate.
- A track is any `IMomentTrack`. `SampleTrack<T>` writes one row per `Append` without allocating.
- `Recorder.AddInfo(key, () => value)` adds a fact to the index: the scene, the build, the commit.
- `MomentAutoStart.Allowed = false` keeps the capsule from starting by itself for a session, and
  `MomentCapsuleBehaviour.Shutdown()` removes a running one.
- `MomentRecorder.AnyRequested` and `AnySaved` are raised for every press and every saved moment.

## Settings

The panel's settings foldout edits `UserSettings/MomentCapsule.json`; a player build uses the
defaults.

| Setting | Default | What it does |
|---|---|---|
| Seconds before | 8 | How far back a press reaches. |
| Seconds after | 2 | How long it keeps recording after the press. |
| Frames per second | 4 | How many frames are kept per second. |
| Frame width | 480 | Width of a kept frame in pixels; the height follows the screen. |
| Output folder | `Moments` under the persistent data path | A relative path is taken from the project root in the editor. |
| Start by itself | on | Off, the capsule runs only when your code calls `GetOrCreate`. |
| Hotkey | `F9` | A key name such as `F9`, `M` or `Space`; empty for none. |
| Keep the console log | on | Saves the console messages of the window as `log.csv`. |
| Keep frame times | on | Saves the duration of every rendered frame in the window as `frametimes.csv`. |
| Notification at the press | on | "Moment marked" over the Game view. |
| Open the panel after Play mode | on | Only when the session saved a moment. |

The capsule never starts by itself in a release build or during a Test Framework run. A press
saves when the game clock passes the press plus the seconds after, when twice that has passed in
real time (a paused game), or when Play mode ends.

## What it costs

- **Memory:** `(before + after + 1) × fps × width × height × 3` bytes of pooled arrays, held all
  session: about 17 MB at the defaults on a 16:9 screen. Plus a screen-sized and a frame-sized
  render texture on the GPU, and your track's capacity times the size of its row.
- **Frame time:** reading the screen back is asynchronous, so the main thread does not wait for
  the GPU. Measured in one project at the defaults, a still scene showed no change in median
  frame time with the capsule on.
- **At a press:** the frames and the sheet are encoded once, off the main thread. The first press
  of a session copies the frame window into new arrays, which can cost one slow frame when the
  window closes; later presses reuse them.

## Known limits

This is version 0.1.0, built and used in one project on Unity 6000.3, Linux, OpenGL.

- Frame orientation has been checked on OpenGL only. If frames come out upside down on another
  graphics API, open an issue naming the API.
- The no-code path (F9, nothing else) is covered by the package's tests but has not been run in a
  second project: the project it was built in binds its own key.
- The legacy input manager branch compiles and has not been run.
- With Run In Background off, an unfocused editor stops drawing and the frames repeat.

## Tests

The package's EditMode tests show in the Test Runner when the package is embedded in a project's
`Packages` folder; a package installed from a git URL needs a `testables` entry in `manifest.json`.

## License

MIT. See [LICENSE.md](LICENSE.md).
