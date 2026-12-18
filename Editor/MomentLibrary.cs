using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace MomentCapsule.Panel
{
    /// A listed moment with the values the panel and the commands show.
    public sealed class MomentRow
    {
        public string Directory;
        public MomentManifest Manifest;
        public string Id => Manifest.id;
        public DateTime CreatedUtc;
        public DateTime CreatedLocal;
        public double WindowSeconds;
        public bool IsWaiting;
        public int StretchCount;
        public string SheetPath;
    }

    /// One kept frame: its file and its seconds from the press.
    public sealed class MomentFrame
    {
        public string Path;
        public float Time;
        public string Label;
    }

    /// The stretch between two selected frames, in time order.
    public sealed class FrameRange
    {
        public int First;
        public int Last;
        public float From;
        public float To;
    }

    /// `moment.json` with every file path made absolute, as the commands return it.
    public sealed class MomentDescription
    {
        public string folder;
        public int schema;
        public string id;
        public string createdUtc;
        public double pressTime;
        public double secondsBefore;
        public double secondsAfter;
        public double windowStart;
        public double windowEnd;
        public string note;
        public List<MomentStretchNote> notes;
        public List<MomentInfo> info;
        public List<MomentTrackEntry> tracks;
        public List<MomentFrameEntry> frames;
        public List<MomentSheetEntry> sheets;
    }

    /// What the panel and the commands show of the moments under one output folder. Plain
    /// logic over `MomentBundle`; the window and the commands are thin views over it.
    public sealed class MomentLibrary
    {
        private const string CreatedFormat = "yyyy-MM-dd'T'HH:mm:ss'Z'";
        private const float CoverTolerance = 1e-4f;

        public MomentLibrary(string outputDirectory)
        {
            OutputDirectory = string.IsNullOrEmpty(outputDirectory) ? string.Empty : Path.GetFullPath(outputDirectory);
        }

        public string OutputDirectory { get; }

        /// The finished moments, newest first; `limit` of 0 or less means all.
        public List<MomentRow> Rows(int limit = 0)
        {
            List<MomentRow> rows = new();
            foreach (MomentListing listing in MomentBundle.List(OutputDirectory))
            {
                rows.Add(MakeRow(listing));
                if (limit > 0 && rows.Count >= limit)
                {
                    break;
                }
            }

            return rows;
        }

        /// A string that changes when a moment is added or removed or an index is rewritten:
        /// what a view compares to know whether its list is stale, without reading any index.
        public string Signature()
        {
            System.Text.StringBuilder signature = new(OutputDirectory);
            if (!Directory.Exists(OutputDirectory))
            {
                return signature.ToString();
            }

            string[] folders = Directory.GetDirectories(OutputDirectory);
            Array.Sort(folders, StringComparer.Ordinal);
            foreach (string folder in folders)
            {
                FileInfo manifest = new(Path.Combine(folder, MomentBundle.ManifestFileName));
                if (manifest.Exists)
                {
                    signature.Append('|').Append(Path.GetFileName(folder))
                        .Append(':').Append(manifest.LastWriteTimeUtc.Ticks)
                        .Append(':').Append(manifest.Length);
                }
            }

            return signature.ToString();
        }

        /// Shrinks an image to `targetWidth`, keeping its shape, by averaging the source pixels
        /// each target pixel covers. Returns `source` when it is already that narrow. Runs on
        /// the CPU, so the result does not depend on the render state of the caller.
        public static Color32[] Downscale(Color32[] source, int width, int height, int targetWidth, out int targetHeight)
        {
            if (targetWidth >= width)
            {
                targetHeight = height;
                return source;
            }

            targetHeight = Math.Max(1, (int)Math.Round(height * (double)targetWidth / width));
            Color32[] result = new Color32[targetWidth * targetHeight];
            for (int y = 0; y < targetHeight; y++)
            {
                int y0 = y * height / targetHeight;
                int y1 = Math.Max(y0 + 1, (y + 1) * height / targetHeight);
                for (int x = 0; x < targetWidth; x++)
                {
                    int x0 = x * width / targetWidth;
                    int x1 = Math.Max(x0 + 1, (x + 1) * width / targetWidth);
                    int r = 0, g = 0, b = 0, a = 0;
                    for (int sy = y0; sy < y1; sy++)
                    {
                        int row = sy * width;
                        for (int sx = x0; sx < x1; sx++)
                        {
                            Color32 pixel = source[row + sx];
                            r += pixel.r;
                            g += pixel.g;
                            b += pixel.b;
                            a += pixel.a;
                        }
                    }

                    int count = (x1 - x0) * (y1 - y0);
                    result[y * targetWidth + x] = new Color32(
                        (byte)(r / count), (byte)(g / count), (byte)(b / count), (byte)(a / count));
                }
            }

            return result;
        }

        /// The newest finished moment, or null when there is none.
        public MomentRow Newest()
        {
            List<MomentRow> newest = Rows(1);
            return newest.Count > 0 ? newest[0] : null;
        }

        /// What to paste to an agent: the folder, and which files to read first.
        public static string AgentPrompt(MomentRow row)
        {
            return Path.GetFullPath(row.Directory) + "\nRead " + MomentBundle.BriefFileName
                + " in that folder first, then sheet.png.";
        }

        public MomentRow Find(string id)
        {
            return Rows().Find(row => row.Id == id);
        }

        /// How many moments were created at or after `utc`.
        public int CountSince(DateTime utc)
        {
            return Rows().FindAll(row => row.CreatedUtc >= utc).Count;
        }

        public MomentDescription Describe(string id)
        {
            MomentRow row = Find(id);
            return row == null ? null : Describe(row);
        }

        public MomentDescription Describe(MomentRow row)
        {
            MomentManifest manifest = row.Manifest;
            MomentDescription description = new()
            {
                folder = row.Directory,
                schema = manifest.schema,
                id = manifest.id,
                createdUtc = manifest.createdUtc,
                pressTime = manifest.pressTime,
                secondsBefore = manifest.secondsBefore,
                secondsAfter = manifest.secondsAfter,
                windowStart = manifest.windowStart,
                windowEnd = manifest.windowEnd,
                note = manifest.note,
                notes = manifest.notes,
                info = manifest.info,
                tracks = new List<MomentTrackEntry>(),
                frames = new List<MomentFrameEntry>(),
                sheets = new List<MomentSheetEntry>(),
            };
            foreach (MomentTrackEntry track in manifest.tracks)
            {
                description.tracks.Add(new MomentTrackEntry
                {
                    file = Absolute(row.Directory, track.file),
                    rows = track.rows,
                    summary = track.summary,
                });
            }

            foreach (MomentFrameEntry frame in manifest.frames)
            {
                description.frames.Add(new MomentFrameEntry { file = Absolute(row.Directory, frame.file), t = frame.t });
            }

            foreach (MomentSheetEntry sheet in manifest.sheets)
            {
                description.sheets.Add(new MomentSheetEntry
                {
                    file = Absolute(row.Directory, sheet.file),
                    columns = sheet.columns,
                    cellWidth = sheet.cellWidth,
                    cellHeight = sheet.cellHeight,
                    times = new List<float>(sheet.times),
                });
            }

            return description;
        }

        /// A moment with neither a note on the whole nor a note on any stretch.
        public static bool IsWaiting(MomentManifest manifest)
        {
            return string.IsNullOrWhiteSpace(manifest.note) && manifest.notes.Count == 0;
        }

        /// The kept frames whose files exist, in time order.
        public static List<MomentFrame> Frames(MomentRow row)
        {
            List<MomentFrame> frames = new();
            foreach (MomentFrameEntry entry in row.Manifest.frames)
            {
                string path = Absolute(row.Directory, entry.file);
                if (File.Exists(path))
                {
                    frames.Add(new MomentFrame { Path = path, Time = entry.t, Label = FrameLabel(entry.t) });
                }
            }

            frames.Sort((a, b) => a.Time.CompareTo(b.Time));
            return frames;
        }

        public static string FrameLabel(float seconds)
        {
            return seconds.ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture) + "s";
        }

        /// The stretch from the frame at `anchor` to the frame at `other`, in either order.
        public static FrameRange Select(IReadOnlyList<MomentFrame> frames, int anchor, int other)
        {
            int first = Mathf.Min(anchor, other);
            int last = Mathf.Max(anchor, other);
            return new FrameRange { First = first, Last = last, From = frames[first].Time, To = frames[last].Time };
        }

        /// A note with no text yet on the selected stretch.
        public static MomentStretchNote NewStretch(FrameRange range)
        {
            return new MomentStretchNote { from = range.From, to = range.To, text = string.Empty };
        }

        /// Whether the frame at `seconds` lies inside the stretch.
        public static bool Covers(MomentStretchNote note, float seconds)
        {
            return seconds >= note.from - CoverTolerance && seconds <= note.to + CoverTolerance;
        }

        /// Whether leaving Play mode should bring the panel up.
        public static bool ShouldOpenPanel(int newMoments, bool enabled)
        {
            return enabled && newMoments > 0;
        }

        private static MomentRow MakeRow(MomentListing listing)
        {
            MomentManifest manifest = listing.Manifest;
            DateTime created = ParseCreated(manifest.createdUtc);
            string sheet = manifest.sheets.Count > 0 ? Absolute(listing.Directory, manifest.sheets[0].file) : null;
            return new MomentRow
            {
                Directory = listing.Directory,
                Manifest = manifest,
                CreatedUtc = created,
                CreatedLocal = created.ToLocalTime(),
                WindowSeconds = Math.Max(0.0, manifest.windowEnd - manifest.windowStart),
                IsWaiting = IsWaiting(manifest),
                StretchCount = manifest.notes.Count,
                SheetPath = sheet != null && File.Exists(sheet) ? sheet : null,
            };
        }

        private static DateTime ParseCreated(string text)
        {
            return DateTime.TryParseExact(
                text,
                CreatedFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out DateTime parsed)
                ? parsed
                : DateTime.MinValue;
        }

        private static string Absolute(string directory, string relative)
        {
            return Path.Combine(directory, relative.Replace('/', Path.DirectorySeparatorChar));
        }
    }
}
