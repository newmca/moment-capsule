using System;
using System.Collections.Generic;

namespace MomentCapsule
{
    /// The content of `moment.json`. Field names are the file's keys, so they are lower camel
    /// case; `JsonUtility` writes lists of pairs rather than dictionaries.
    [Serializable]
    public sealed class MomentManifest
    {
        public const int CurrentSchema = 1;

        public int schema = CurrentSchema;
        public string id = string.Empty;
        public string createdUtc = string.Empty;

        /// Host-clock seconds of the press and of the window the files cover.
        public double pressTime;
        public double secondsBefore;
        public double secondsAfter;
        public double windowStart;
        public double windowEnd;

        public string note = string.Empty;
        public List<MomentStretchNote> notes = new();
        public List<MomentInfo> info = new();
        public List<MomentTrackEntry> tracks = new();
        public List<MomentFrameEntry> frames = new();
        public List<MomentSheetEntry> sheets = new();
    }

    /// A note on a stretch of the moment: `from` and `to` are seconds from the press, the times
    /// of the first and last frame the note covers. Stretches may overlap.
    [Serializable]
    public sealed class MomentStretchNote
    {
        public float from;
        public float to;
        public string text = string.Empty;
    }

    [Serializable]
    public sealed class MomentInfo
    {
        public string key = string.Empty;
        public string value = string.Empty;
    }

    [Serializable]
    public sealed class MomentTrackEntry
    {
        public string file = string.Empty;
        public int rows;

        /// One line about the rows, when the track offers one.
        public string summary = string.Empty;
    }

    /// A kept frame; `t` is seconds from the press, negative before it.
    [Serializable]
    public sealed class MomentFrameEntry
    {
        public string file = string.Empty;
        public float t;
    }

    /// A contact sheet: `times` lists each cell's seconds from the press, row by row.
    [Serializable]
    public sealed class MomentSheetEntry
    {
        public string file = string.Empty;
        public int columns;
        public int cellWidth;
        public int cellHeight;
        public List<float> times = new();
    }

    /// Raised once a moment's files are closed, or when writing them failed.
    public sealed class MomentSaved
    {
        public MomentSaved(string id, string directory, string error)
        {
            Id = id;
            Directory = directory;
            Error = error;
        }

        public string Id { get; }

        /// The finished folder; with an error, the folder the write started.
        public string Directory { get; }

        /// Null on success.
        public string Error { get; }

        public bool Success => Error == null;
    }
}
