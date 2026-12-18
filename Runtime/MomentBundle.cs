using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MomentCapsule
{
    /// A finished moment on disk, as listed.
    public sealed class MomentListing
    {
        public string Directory;
        public MomentManifest Manifest;
    }

    /// Reads and amends the moments under an output folder. Main thread only: it uses
    /// `JsonUtility`.
    public static class MomentBundle
    {
        public const string ManifestFileName = "moment.json";
        public const string BriefFileName = "moment.md";
        public const string IncompleteSuffix = ".incomplete";

        private const string TempSuffix = ".tmp";

        public static MomentManifest Read(string directory)
        {
            string path = Path.Combine(directory, ManifestFileName);
            MomentManifest manifest = JsonUtility.FromJson<MomentManifest>(File.ReadAllText(path));
            return manifest ?? throw new InvalidDataException("Not a moment index: " + path);
        }

        /// Replaces the note and keeps every other field. The index is written to a temporary
        /// file and moved over the old one, so a crash leaves the old index whole.
        public static void SetNote(string directory, string note)
        {
            SetNote(directory, note, null);
        }

        /// `beforeCommit` runs after the temporary file is written and before it replaces the
        /// index: the point a crash would land on.
        internal static void SetNote(string directory, string note, Action beforeCommit)
        {
            Rewrite(directory, manifest => manifest.note = note ?? string.Empty, beforeCommit);
        }

        /// Replaces the whole list of stretch notes and keeps every other field, written the same
        /// way as `SetNote`. A stretch whose `from` is after its `to` is stored with the two
        /// swapped; a stretch whose text is empty or only whitespace is dropped.
        public static void SetNotes(string directory, IEnumerable<MomentStretchNote> notes)
        {
            SetNotes(directory, notes, null);
        }

        internal static void SetNotes(string directory, IEnumerable<MomentStretchNote> notes, Action beforeCommit)
        {
            List<MomentStretchNote> kept = new();
            foreach (MomentStretchNote note in notes ?? Array.Empty<MomentStretchNote>())
            {
                if (note == null || string.IsNullOrWhiteSpace(note.text))
                {
                    continue;
                }

                kept.Add(new MomentStretchNote
                {
                    from = Math.Min(note.from, note.to),
                    to = Math.Max(note.from, note.to),
                    text = note.text,
                });
            }

            Rewrite(directory, manifest => manifest.notes = kept, beforeCommit);
        }

        private static void Rewrite(string directory, Action<MomentManifest> change, Action beforeCommit)
        {
            MomentManifest manifest = Read(directory);
            change(manifest);
            string path = Path.Combine(directory, ManifestFileName);
            string temp = path + TempSuffix;
            File.WriteAllText(temp, JsonUtility.ToJson(manifest, true));
            beforeCommit?.Invoke();
            File.Replace(temp, path, null);
            WriteBrief(directory, manifest);
        }

        /// Rewrites `moment.md` from the index, the same way, so it never shows a note the index
        /// does not hold.
        private static void WriteBrief(string directory, MomentManifest manifest)
        {
            string path = Path.Combine(directory, BriefFileName);
            string temp = path + TempSuffix;
            File.WriteAllText(temp, MomentBrief.Build(manifest));
            if (File.Exists(path))
            {
                File.Replace(temp, path, null);
            }
            else
            {
                File.Move(temp, path);
            }
        }

        /// The finished moments under `outputDirectory`, newest first. Folders that are still
        /// being written, and folders without an index, are skipped.
        public static List<MomentListing> List(string outputDirectory)
        {
            List<MomentListing> listing = new();
            if (!Directory.Exists(outputDirectory))
            {
                return listing;
            }

            foreach (string directory in Directory.GetDirectories(outputDirectory))
            {
                if (directory.EndsWith(IncompleteSuffix, StringComparison.Ordinal)
                    || !File.Exists(Path.Combine(directory, ManifestFileName)))
                {
                    continue;
                }

                try
                {
                    listing.Add(new MomentListing { Directory = directory, Manifest = Read(directory) });
                }
                catch (Exception e) when (e is IOException || e is ArgumentException || e is InvalidDataException)
                {
                    // An index that does not parse is not a moment.
                }
            }

            listing.Sort((a, b) => string.CompareOrdinal(Path.GetFileName(b.Directory), Path.GetFileName(a.Directory)));
            return listing;
        }
    }
}
