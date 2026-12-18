using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace MomentCapsule
{
    /// The Markdown an agent reads first: what a moment is and which file answers what. It is
    /// built from the index alone and names files relative to the moment's folder.
    public static class MomentBrief
    {
        private const float CoverTolerance = 1e-4f;

        public static string Build(MomentManifest manifest)
        {
            if (manifest == null)
            {
                throw new ArgumentNullException(nameof(manifest));
            }

            StringBuilder text = new();
            text.Append("# Moment ").Append(manifest.id).Append("\n\n");
            text.Append("- Created: ").Append(manifest.createdUtc).Append(" (UTC)\n");
            text.Append("- Window: ").Append(Number(manifest.secondsBefore)).Append(" s before the press, ")
                .Append(Number(manifest.secondsAfter)).Append(" s after\n");

            // A press early in a session, or a session that ends first, keeps less than was asked.
            text.Append("- Kept: ").Append(Offset(manifest.windowStart - manifest.pressTime)).Append(" s to ")
                .Append(Offset(manifest.windowEnd - manifest.pressTime)).Append(" s around the press\n\n");

            text.Append("## Note on the whole moment\n\n");
            text.Append(string.IsNullOrWhiteSpace(manifest.note)
                ? "No note was written for the whole moment."
                : manifest.note.Trim()).Append("\n\n");

            AppendStretchNotes(text, manifest);
            AppendFiles(text, manifest);
            AppendInfo(text, manifest);
            return text.ToString();
        }

        private static void AppendStretchNotes(StringBuilder text, MomentManifest manifest)
        {
            text.Append("## Stretch notes\n\n");
            if (manifest.notes.Count == 0)
            {
                text.Append("No notes on stretches.\n\n");
                return;
            }

            text.Append("Times are seconds from the press; negative is before it.\n\n");
            foreach (MomentStretchNote note in manifest.notes)
            {
                text.Append("### ").Append(Seconds(note.from)).Append(" .. ").Append(Seconds(note.to)).Append("\n\n");
                text.Append((note.text ?? string.Empty).Trim()).Append("\n\n");
                List<string> inside = new();
                foreach (MomentFrameEntry frame in manifest.frames)
                {
                    if (frame.t >= note.from - CoverTolerance && frame.t <= note.to + CoverTolerance)
                    {
                        inside.Add("`" + frame.file + "`");
                    }
                }

                text.Append(inside.Count == 0
                    ? "No kept frame falls inside this stretch."
                    : "Frames: " + string.Join(", ", inside)).Append("\n\n");
            }
        }

        private static void AppendFiles(StringBuilder text, MomentManifest manifest)
        {
            text.Append("## Files\n\n");
            foreach (MomentSheetEntry sheet in manifest.sheets)
            {
                text.Append("- `").Append(sheet.file)
                    .Append("`: contact sheet of the kept frames, each labelled in seconds from the press. Look at this first.\n");
            }

            foreach (MomentTrackEntry track in manifest.tracks)
            {
                text.Append("- `").Append(track.file).Append("`: ").Append(Count(track.rows, "row"));
                if (!string.IsNullOrEmpty(track.summary))
                {
                    text.Append(" (").Append(track.summary).Append(')');
                }

                text.Append('\n');
            }

            if (manifest.frames.Count > 0)
            {
                text.Append("- ").Append(Count(manifest.frames.Count, "frame")).Append(", from `")
                    .Append(manifest.frames[0].file).Append("` to `")
                    .Append(manifest.frames[manifest.frames.Count - 1].file).Append("`\n");
            }

            text.Append('\n');
        }

        private static void AppendInfo(StringBuilder text, MomentManifest manifest)
        {
            text.Append("## Info\n\n");
            if (manifest.info.Count == 0)
            {
                text.Append("None.\n");
                return;
            }

            foreach (MomentInfo pair in manifest.info)
            {
                text.Append("- ").Append(pair.key).Append(": ")
                    .Append((pair.value ?? string.Empty).Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' '))
                    .Append('\n');
            }
        }

        private static string Count(int count, string noun)
        {
            return count.ToString(CultureInfo.InvariantCulture) + " " + noun + (count == 1 ? string.Empty : "s");
        }

        private static string Offset(double seconds)
        {
            return seconds.ToString("+0.00;-0.00;0.00", System.Globalization.CultureInfo.InvariantCulture);
        }

        private static string Number(double value)
        {
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private static string Seconds(float value)
        {
            return value.ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture) + " s";
        }
    }
}
