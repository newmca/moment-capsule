# Changelog

## [0.1.0] - 2026-12-18

### Added

- A press saves the last seconds of a session as one folder: screen frames, a contact sheet, the
  host's per-tick track and an index (`moment.json`).
- `MomentRecorder`, `SampleTrack<T>` and `MomentCapsuleBehaviour` for a host to feed and press.
- Notes on a whole moment and on stretches of frames, rewritten through a temporary file.
- `Window > Moment Capsule`: the moments with thumbnails, frames, notes, copy path, reveal and
  settings; opens after Play mode that saved a moment.
- Unity Pipeline commands `moment list` and `moment get`, compiled only when Pipeline 1.0.0 or
  later is installed.
- Starts by itself when play begins, in the editor and development builds and never during a Test
  Framework run, with a built-in hotkey (F9) read from the Input System or the legacy input
  manager. `MomentCapsuleBehaviour.Created` lets a host configure it as it is created.
- A notification on the Game view at the press, drawn by the editor.
- The panel keeps an open moment and its selected frames when the editor regains focus, and
  rebuilds its list only when the folder changed.
- `moment.md` in every moment: a Markdown brief of the notes, the frames each stretch note covers
  and every file, written with the moment and rewritten with each note (`MomentBrief.Build`).
- Built-in tracks `log.csv` (console messages in the window) and `frametimes.csv` (the duration of
  every rendered frame), each switched by a setting (`CaptureLog`, `CaptureFrameTimes`) and by a
  toggle in the panel.
- A one-line summary per track in `moment.json` and the brief (`IMomentTrackSummary`,
  `MomentTrackEntry.summary`): error, warning and message counts for the log; frame count, median
  and slowest frame for the frame times.
- "Copy for agent" in the panel puts the folder path and what to read first on the clipboard.
- `unity command moment get` without `--id` shows the newest moment.
