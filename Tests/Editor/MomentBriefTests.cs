using System.IO;
using NUnit.Framework;

namespace MomentCapsule.Tests
{
    public sealed class MomentBriefTests
    {
        private static MomentManifest Manifest()
        {
            MomentManifest manifest = new()
            {
                id = "20261218T143550Z_01",
                createdUtc = "2026-12-18T14:35:50Z",
                secondsBefore = 8,
                secondsAfter = 2,
                note = "The car left the track at turn 3.",
            };
            foreach (float t in new[] { -3f, -2f, -1f, 0f, 1f })
            {
                manifest.frames.Add(new MomentFrameEntry { file = MomentBundleWriter.FrameFileName(t), t = t });
            }

            manifest.sheets.Add(new MomentSheetEntry { file = "sheet.png", columns = 4 });
            manifest.tracks.Add(new MomentTrackEntry { file = "telemetry.csv", rows = 945 });
            manifest.tracks.Add(new MomentTrackEntry { file = "log.csv", rows = 17, summary = "2 errors, 1 warning, 14 messages" });
            manifest.notes.Add(new MomentStretchNote { from = -2f, to = -1f, text = "Brakes locked here." });
            manifest.info.Add(new MomentInfo { key = "scene", value = "Harbour" });
            return manifest;
        }

        [Test]
        public void TheBrief_HasItsSectionsInOrder()
        {
            string brief = MomentBrief.Build(Manifest());

            int title = brief.IndexOf("# Moment 20261218T143550Z_01", System.StringComparison.Ordinal);
            int created = brief.IndexOf("2026-12-18T14:35:50Z", System.StringComparison.Ordinal);
            int window = brief.IndexOf("8 s before the press, 2 s after", System.StringComparison.Ordinal);
            int whole = brief.IndexOf("## Note on the whole moment", System.StringComparison.Ordinal);
            int stretches = brief.IndexOf("## Stretch notes", System.StringComparison.Ordinal);
            int files = brief.IndexOf("## Files", System.StringComparison.Ordinal);
            int info = brief.IndexOf("## Info", System.StringComparison.Ordinal);

            Assert.AreEqual(0, title, "the title opens the brief");
            Assert.Less(title, created);
            Assert.Less(created, window);
            Assert.Less(window, whole);
            Assert.Less(whole, stretches);
            Assert.Less(stretches, files);
            Assert.Less(files, info);
            StringAssert.Contains("UTC", brief.Substring(created, window - created));
            StringAssert.Contains("The car left the track at turn 3.", brief.Substring(whole, stretches - whole));
            StringAssert.Contains("scene: Harbour", brief.Substring(info));
        }

        [Test]
        public void AnEmptyNote_PrintsTheNoneLine()
        {
            MomentManifest manifest = Manifest();
            manifest.note = "  ";

            string brief = MomentBrief.Build(manifest);

            int whole = brief.IndexOf("## Note on the whole moment", System.StringComparison.Ordinal);
            int stretches = brief.IndexOf("## Stretch notes", System.StringComparison.Ordinal);
            StringAssert.Contains("No note was written for the whole moment.", brief.Substring(whole, stretches - whole));
        }

        [Test]
        public void AStretchNote_ListsExactlyTheFramesInsideIt()
        {
            string brief = MomentBrief.Build(Manifest());

            int stretches = brief.IndexOf("## Stretch notes", System.StringComparison.Ordinal);
            int files = brief.IndexOf("## Files", System.StringComparison.Ordinal);
            string block = brief.Substring(stretches, files - stretches);

            StringAssert.Contains("-2.00 s", block);
            StringAssert.Contains("-1.00 s", block);
            StringAssert.Contains("Brakes locked here.", block);
            StringAssert.Contains("frames/f_-02.00.jpg", block);
            StringAssert.Contains("frames/f_-01.00.jpg", block);
            StringAssert.DoesNotContain("frames/f_-03.00.jpg", block);
            StringAssert.DoesNotContain("frames/f_+00.00.jpg", block);
            StringAssert.DoesNotContain("frames/f_+01.00.jpg", block);
        }

        [Test]
        public void AMomentWithoutStretchNotes_SaysSo()
        {
            MomentManifest manifest = Manifest();
            manifest.notes.Clear();

            string brief = MomentBrief.Build(manifest);

            int stretches = brief.IndexOf("## Stretch notes", System.StringComparison.Ordinal);
            int files = brief.IndexOf("## Files", System.StringComparison.Ordinal);
            StringAssert.Contains("No notes on stretches.", brief.Substring(stretches, files - stretches));
        }

        [Test]
        public void TheFilesSection_NamesTheSheetFirst_EveryTrackAndTheFrameRange()
        {
            string brief = MomentBrief.Build(Manifest());

            string files = brief.Substring(brief.IndexOf("## Files", System.StringComparison.Ordinal));
            int sheet = files.IndexOf("`sheet.png`", System.StringComparison.Ordinal);
            int telemetry = files.IndexOf("`telemetry.csv`", System.StringComparison.Ordinal);
            int frames = files.IndexOf("`frames/f_-03.00.jpg`", System.StringComparison.Ordinal);

            Assert.GreaterOrEqual(sheet, 0);
            Assert.Less(sheet, telemetry);
            Assert.Less(telemetry, frames);
            StringAssert.Contains("Look at this first", files);
            StringAssert.Contains("5 frames", files);
            StringAssert.Contains("`frames/f_+01.00.jpg`", files);
            StringAssert.Contains("- `telemetry.csv`: 945 rows\n", files, "a track without a summary ends after its rows");
        }

        [Test]
        public void ATrackSummary_IsPrintedBesideItsRowCount()
        {
            string brief = MomentBrief.Build(Manifest());

            StringAssert.Contains("- `log.csv`: 17 rows (2 errors, 1 warning, 14 messages)\n", brief);
        }

        [Test]
        public void TheBrief_NamesFilesRelativeToTheFolder()
        {
            using TestFolder folder = new();
            MomentRecorder recorder = new(new MomentSettings { OutputDirectory = folder.Path });
            recorder.AddTrack(TestTracks.Make("telemetry.csv", 16));
            TestTracks.PushFrames(recorder, 0.0, 0.5, 6);
            recorder.Tick(2.0, 2.0);
            string directory = Path.Combine(folder.Path, recorder.Request(2.0));
            recorder.Flush();

            string brief = File.ReadAllText(Path.Combine(directory, MomentBundle.BriefFileName));

            StringAssert.DoesNotContain(folder.Path, brief);
            StringAssert.DoesNotContain(directory, brief);
            StringAssert.DoesNotContain(Path.GetFileName(folder.Path), brief);
        }

        [Test]
        public void TheBrief_SaysWhatWasKept_WhenThatIsLessThanAsked()
        {
            MomentManifest manifest = new()
            {
                id = "20260101T000000Z_01",
                pressTime = 10.0,
                secondsBefore = 8.0,
                secondsAfter = 2.0,
                windowStart = 6.36,
                windowEnd = 11.87,
            };

            string brief = MomentBrief.Build(manifest);

            StringAssert.Contains("- Kept: -3.64 s to +1.87 s around the press", brief);
        }
    }
}
