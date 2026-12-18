using System;
using System.Collections.Generic;
using System.IO;
using MomentCapsule.Panel;
using NUnit.Framework;
using UnityEngine;

namespace MomentCapsule.Tests
{
    public sealed class MomentLibraryTests
    {
        private TestFolder _folder;
        private MomentLibrary _library;

        [SetUp]
        public void SetUp()
        {
            _folder = new TestFolder();
            _library = new MomentLibrary(_folder.Path);
        }

        [TearDown]
        public void TearDown()
        {
            _folder.Dispose();
        }

        [Test]
        public void Rows_AreNewestFirst_AndSkipUnfinishedAndForeignFolders()
        {
            WriteBundle("20261218T100000Z_01", new DateTime(2026, 12, 18, 10, 0, 0, DateTimeKind.Utc));
            WriteBundle("20261218T120000Z_01", new DateTime(2026, 12, 18, 12, 0, 0, DateTimeKind.Utc));
            WriteBundle("20261218T110000Z_01", new DateTime(2026, 12, 18, 11, 0, 0, DateTimeKind.Utc));
            Directory.CreateDirectory(Path.Combine(_folder.Path, "20261218T130000Z_01.incomplete"));
            Directory.CreateDirectory(Path.Combine(_folder.Path, "notes"));

            List<MomentRow> rows = _library.Rows();

            CollectionAssert.AreEqual(
                new[] { "20261218T120000Z_01", "20261218T110000Z_01", "20261218T100000Z_01" },
                rows.ConvertAll(row => row.Id));
            Assert.AreEqual(2, _library.Rows(2).Count, "a limit keeps the newest");
            Assert.AreEqual("20261218T110000Z_01", _library.Rows(2)[1].Id);
        }

        [Test]
        public void TheSignature_StaysTheSame_UntilAMomentIsAddedOrItsNoteChanges()
        {
            WriteBundle("20261218T100000Z_01", new DateTime(2026, 12, 18, 10, 0, 0, DateTimeKind.Utc));
            string first = _library.Signature();

            Assert.AreEqual(first, _library.Signature(), "nothing changed");

            MomentBundle.SetNote(Path.Combine(_folder.Path, "20261218T100000Z_01"), "a note");
            string noted = _library.Signature();
            Assert.AreNotEqual(first, noted, "a note was written");

            WriteBundle("20261218T110000Z_01", new DateTime(2026, 12, 18, 11, 0, 0, DateTimeKind.Utc));
            Assert.AreNotEqual(noted, _library.Signature(), "a moment was added");
        }

        [Test]
        public void Downscale_AveragesThePixelsEachTargetPixelCovers_AndKeepsTheShape()
        {
            Color32 red = new(200, 0, 0, 255);
            Color32 blue = new(0, 0, 100, 255);
            Color32 green = new(0, 80, 0, 255);
            // 4 x 2, rows bottom first: the left half red over green, the right half blue.
            Color32[] source =
            {
                green, green, blue, blue,
                red, red, blue, blue,
            };

            Color32[] small = MomentLibrary.Downscale(source, 4, 2, 2, out int height);

            Assert.AreEqual(1, height);
            Assert.AreEqual(2, small.Length);
            Assert.AreEqual(new Color32(100, 40, 0, 255), small[0]);
            Assert.AreEqual(blue, small[1]);
        }

        [Test]
        public void Downscale_ReturnsTheSource_WhenItIsAlreadySmallEnough()
        {
            Color32[] source = { new(1, 2, 3, 255), new(4, 5, 6, 255) };

            Color32[] same = MomentLibrary.Downscale(source, 2, 1, 4, out int height);

            Assert.AreSame(source, same);
            Assert.AreEqual(1, height);
        }

        [Test]
        public void Rows_CarryTheWindowLengthTheLocalTimeAndTheSheet()
        {
            DateTime created = new(2026, 12, 18, 10, 30, 15, DateTimeKind.Utc);
            WriteBundle("20261218T103015Z_01", created, windowStart: 100.0, windowEnd: 107.5);

            MomentRow row = _library.Rows()[0];

            Assert.AreEqual(7.5, row.WindowSeconds, 1e-9);
            Assert.AreEqual(created, row.CreatedUtc);
            Assert.AreEqual(created.ToLocalTime(), row.CreatedLocal);
            Assert.AreEqual(Path.Combine(_folder.Path, "20261218T103015Z_01", "sheet.png"), row.SheetPath);
        }

        [Test]
        public void IsWaiting_UntilTheWholeMomentOrAStretchHasANote()
        {
            Assert.IsTrue(MomentLibrary.IsWaiting(new MomentManifest()));
            Assert.IsTrue(MomentLibrary.IsWaiting(new MomentManifest { note = "  \n" }));
            Assert.IsFalse(MomentLibrary.IsWaiting(new MomentManifest { note = "front let go" }));
            Assert.IsFalse(MomentLibrary.IsWaiting(new MomentManifest
            {
                notes = new List<MomentStretchNote> { new() { from = -2f, to = -1f, text = "slid" } },
            }));
        }

        [Test]
        public void Rows_MarkWaitingFromTheIndexOnDisk_AndCountStretches()
        {
            string waiting = WriteBundle("20261218T100000Z_01", new DateTime(2026, 12, 18, 10, 0, 0, DateTimeKind.Utc));
            string noted = WriteBundle("20261218T110000Z_01", new DateTime(2026, 12, 18, 11, 0, 0, DateTimeKind.Utc));
            MomentBundle.SetNotes(noted, new[] { new MomentStretchNote { from = -3f, to = -1f, text = "slid" } });

            Assert.IsTrue(_library.Find("20261218T100000Z_01").IsWaiting);
            MomentRow row = _library.Find("20261218T110000Z_01");
            Assert.IsFalse(row.IsWaiting);
            Assert.AreEqual(1, row.StretchCount);
            Assert.IsNull(_library.Find("nope"));
            Assert.IsNotNull(waiting);
        }

        [Test]
        public void CountSince_CountsMomentsCreatedAtOrAfterTheInstant()
        {
            WriteBundle("20261218T100000Z_01", new DateTime(2026, 12, 18, 10, 0, 0, DateTimeKind.Utc));
            WriteBundle("20261218T110000Z_01", new DateTime(2026, 12, 18, 11, 0, 0, DateTimeKind.Utc));
            WriteBundle("20261218T120000Z_01", new DateTime(2026, 12, 18, 12, 0, 0, DateTimeKind.Utc));

            Assert.AreEqual(2, _library.CountSince(new DateTime(2026, 12, 18, 11, 0, 0, DateTimeKind.Utc)));
            Assert.AreEqual(0, _library.CountSince(new DateTime(2026, 12, 18, 12, 0, 1, DateTimeKind.Utc)));
            Assert.AreEqual(0, new MomentLibrary(Path.Combine(_folder.Path, "missing")).CountSince(DateTime.MinValue));
        }

        [Test]
        public void Frames_AreInTimeOrder_LabelledInSeconds_AndSkipMissingFiles()
        {
            WriteBundle(
                "20261218T100000Z_01",
                new DateTime(2026, 12, 18, 10, 0, 0, DateTimeKind.Utc),
                frames: new[] { 1.5f, -8f, -0.25f, 0f },
                skipFile: -0.25f);

            List<MomentFrame> frames = MomentLibrary.Frames(_library.Rows()[0]);

            CollectionAssert.AreEqual(new[] { -8f, 0f, 1.5f }, frames.ConvertAll(frame => frame.Time));
            CollectionAssert.AreEqual(new[] { "-8.00s", "0.00s", "+1.50s" }, frames.ConvertAll(frame => frame.Label));
            Assert.IsTrue(Path.IsPathRooted(frames[0].Path));
            Assert.IsTrue(File.Exists(frames[0].Path));
        }

        [Test]
        public void Select_GivesTheStretchBetweenTwoFrames_InEitherOrder()
        {
            List<MomentFrame> frames = new();
            foreach (float t in new[] { -2f, -1.75f, -1.5f, -1.25f, -1f })
            {
                frames.Add(new MomentFrame { Time = t });
            }

            FrameRange forward = MomentLibrary.Select(frames, 1, 3);
            FrameRange backward = MomentLibrary.Select(frames, 3, 1);

            foreach (FrameRange range in new[] { forward, backward })
            {
                Assert.AreEqual(1, range.First);
                Assert.AreEqual(3, range.Last);
                Assert.AreEqual(-1.75f, range.From);
                Assert.AreEqual(-1.25f, range.To);
            }

            FrameRange single = MomentLibrary.Select(frames, 2, 2);
            Assert.AreEqual(-1.5f, single.From);
            Assert.AreEqual(-1.5f, single.To);
        }

        [Test]
        public void NewStretch_HasTheRangeTimesAndNoText_AndCoversItsFrames()
        {
            MomentStretchNote note = MomentLibrary.NewStretch(
                new FrameRange { First = 1, Last = 3, From = -1.75f, To = -1.25f });

            Assert.AreEqual(-1.75f, note.from);
            Assert.AreEqual(-1.25f, note.to);
            Assert.AreEqual(string.Empty, note.text);
            Assert.IsTrue(MomentLibrary.Covers(note, -1.75f));
            Assert.IsTrue(MomentLibrary.Covers(note, -1.5f));
            Assert.IsTrue(MomentLibrary.Covers(note, -1.25f));
            Assert.IsFalse(MomentLibrary.Covers(note, -2f));
            Assert.IsFalse(MomentLibrary.Covers(note, -1f));
        }

        [Test]
        public void Describe_MakesEveryFilePathAbsolute_AndKeepsTheContent()
        {
            string directory = WriteBundle(
                "20261218T100000Z_01",
                new DateTime(2026, 12, 18, 10, 0, 0, DateTimeKind.Utc),
                frames: new[] { -1f, 0f });
            MomentBundle.SetNote(directory, "front let go");

            MomentDescription description = _library.Describe("20261218T100000Z_01");

            Assert.AreEqual(directory, description.folder);
            Assert.AreEqual("front let go", description.note);
            Assert.AreEqual(Path.Combine(directory, "telemetry.csv"), description.tracks[0].file);
            Assert.AreEqual(Path.Combine(directory, "sheet.png"), description.sheets[0].file);
            Assert.AreEqual(2, description.frames.Count);
            foreach (MomentFrameEntry frame in description.frames)
            {
                Assert.IsTrue(Path.IsPathRooted(frame.file));
                Assert.IsTrue(File.Exists(frame.file), frame.file);
            }

            Assert.IsNull(_library.Describe("nope"));
            Assert.AreEqual(
                "frames/f_-01.00.jpg",
                MomentBundle.Read(directory).frames[0].file,
                "the index on disk keeps its relative paths");
        }

        [Test]
        public void ShouldOpenPanel_NeedsTheToggleAndANewMoment()
        {
            Assert.IsTrue(MomentLibrary.ShouldOpenPanel(1, true));
            Assert.IsFalse(MomentLibrary.ShouldOpenPanel(0, true));
            Assert.IsFalse(MomentLibrary.ShouldOpenPanel(3, false));
        }

        [Test]
        public void Newest_IsTheLatestMoment_OrNullWhenThereAreNone()
        {
            Assert.IsNull(_library.Newest());

            WriteBundle("20261218T100000Z_01", new DateTime(2026, 12, 18, 10, 0, 0, DateTimeKind.Utc));
            WriteBundle("20261218T120000Z_01", new DateTime(2026, 12, 18, 12, 0, 0, DateTimeKind.Utc));
            WriteBundle("20261218T110000Z_01", new DateTime(2026, 12, 18, 11, 0, 0, DateTimeKind.Utc));

            Assert.AreEqual("20261218T120000Z_01", _library.Newest().Id);
        }

        [Test]
        public void AgentPrompt_GivesTheAbsoluteFolder_ThenWhatToRead()
        {
            WriteBundle("20261218T100000Z_01", new DateTime(2026, 12, 18, 10, 0, 0, DateTimeKind.Utc));
            MomentRow row = _library.Newest();

            string[] lines = MomentLibrary.AgentPrompt(row).Split('\n');

            Assert.AreEqual(2, lines.Length);
            Assert.IsTrue(Path.IsPathRooted(lines[0]));
            Assert.AreEqual(Path.Combine(_folder.Path, "20261218T100000Z_01"), lines[0]);
            Assert.AreEqual("Read moment.md in that folder first, then sheet.png.", lines[1]);
        }

        [Test]
        public void Describe_KeepsATracksSummary()
        {
            string directory = WriteBundle("20261218T100000Z_01", new DateTime(2026, 12, 18, 10, 0, 0, DateTimeKind.Utc));
            MomentManifest manifest = MomentBundle.Read(directory);
            manifest.tracks[0].summary = "3 frames";
            File.WriteAllText(Path.Combine(directory, MomentBundle.ManifestFileName), JsonUtility.ToJson(manifest));

            MomentDescription description = _library.Describe("20261218T100000Z_01");

            Assert.AreEqual("3 frames", description.tracks[0].summary);
        }

        private string WriteBundle(
            string id,
            DateTime created,
            double windowStart = 0.0,
            double windowEnd = 10.0,
            float[] frames = null,
            float skipFile = float.NaN)
        {
            string directory = Path.Combine(_folder.Path, id);
            Directory.CreateDirectory(Path.Combine(directory, "frames"));
            MomentManifest manifest = new()
            {
                id = id,
                createdUtc = created.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", System.Globalization.CultureInfo.InvariantCulture),
                windowStart = windowStart,
                windowEnd = windowEnd,
            };
            manifest.tracks.Add(new MomentTrackEntry { file = "telemetry.csv", rows = 3 });
            manifest.sheets.Add(new MomentSheetEntry { file = "sheet.png", columns = 4, cellWidth = 384, cellHeight = 240 });
            File.WriteAllText(Path.Combine(directory, "telemetry.csv"), "id\n");
            File.WriteAllBytes(Path.Combine(directory, "sheet.png"), new byte[] { 1 });
            foreach (float t in frames ?? Array.Empty<float>())
            {
                string name = "frames/f_" + (t < 0f ? "-" : "+") + Math.Abs(t).ToString("00.00", System.Globalization.CultureInfo.InvariantCulture) + ".jpg";
                if (t == 0f)
                {
                    name = "frames/f_+00.00.jpg";
                }

                manifest.frames.Add(new MomentFrameEntry { file = name, t = t });
                if (!(t == skipFile))
                {
                    File.WriteAllBytes(Path.Combine(directory, name), new byte[] { 1 });
                }
            }

            File.WriteAllText(Path.Combine(directory, "moment.json"), JsonUtility.ToJson(manifest, true));
            return directory;
        }
    }
}
