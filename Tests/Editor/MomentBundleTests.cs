using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace MomentCapsule.Tests
{
    public sealed class MomentBundleTests
    {
        private TestFolder _folder;
        private MomentRecorder _recorder;
        private SampleTrack<Row> _track;

        [SetUp]
        public void SetUp()
        {
            _folder = new TestFolder();
            _recorder = new MomentRecorder(
                new MomentSettings { SecondsBefore = 8f, SecondsAfter = 2f, FramesPerSecond = 4f, OutputDirectory = _folder.Path });
            _track = TestTracks.Make("telemetry.csv", 512);
            _recorder.AddTrack(_track);
        }

        [TearDown]
        public void TearDown()
        {
            _folder.Dispose();
        }

        [Test]
        public void TheManifest_RoundTripsThroughJson_WithEveryField()
        {
            MomentManifest manifest = new()
            {
                id = "20261218T143550Z_01",
                createdUtc = "2026-12-18T14:35:50Z",
                pressTime = 123.45,
                secondsBefore = 8,
                secondsAfter = 2,
                windowStart = 115.45,
                windowEnd = 125.45,
                note = "rear \"stepped\"\nout",
            };
            manifest.info.Add(new MomentInfo { key = "scene", value = "A" });
            manifest.tracks.Add(new MomentTrackEntry { file = "telemetry.csv", rows = 1000 });
            manifest.frames.Add(new MomentFrameEntry { file = "frames/f_-08.00.jpg", t = -8.0f });
            manifest.sheets.Add(new MomentSheetEntry
            {
                file = "sheet.png", columns = 4, cellWidth = 384, cellHeight = 240, times = new List<float> { -8f, -7.75f },
            });

            MomentManifest read = JsonUtility.FromJson<MomentManifest>(JsonUtility.ToJson(manifest, true));

            Assert.AreEqual(MomentManifest.CurrentSchema, read.schema);
            Assert.AreEqual(manifest.id, read.id);
            Assert.AreEqual(manifest.createdUtc, read.createdUtc);
            Assert.AreEqual(123.45, read.pressTime);
            Assert.AreEqual(115.45, read.windowStart);
            Assert.AreEqual(125.45, read.windowEnd);
            Assert.AreEqual(manifest.note, read.note);
            Assert.AreEqual("scene", read.info[0].key);
            Assert.AreEqual(1000, read.tracks[0].rows);
            Assert.AreEqual(-8f, read.frames[0].t);
            Assert.AreEqual(384, read.sheets[0].cellWidth);
            CollectionAssert.AreEqual(new[] { -8f, -7.75f }, read.sheets[0].times);
        }

        [Test]
        public void ARecordedMoment_ReportsAShortWindow_WhenThePressComesEarly()
        {
            for (int i = 0; i <= 5; i++)
            {
                _track.Append(i * 0.5, new Row { Id = i });
            }

            TestTracks.PushFrames(_recorder, 0.25, 0.25, 9);
            _recorder.Tick(2.0, 2.0);
            string id = _recorder.Request(2.0);
            _recorder.Flush();

            MomentManifest manifest = MomentBundle.Read(Path.Combine(_folder.Path, id));
            Assert.AreEqual(2.0, manifest.pressTime);
            Assert.AreEqual(8.0, manifest.secondsBefore);
            Assert.AreEqual(2.0, manifest.secondsAfter);
            Assert.AreEqual(0.0, manifest.windowStart, 1e-9, "the rings began at 0, not at press - 8");
            Assert.AreEqual(2.5, manifest.windowEnd, 1e-9, "the rings ended at 2.5, not at press + 2");
        }

        [Test]
        public void ARecordedMoment_WritesEveryFileItsIndexNames_AndLeavesNoIncompleteFolder()
        {
            for (int i = 0; i <= 20; i++)
            {
                _track.Append(i * 0.5, new Row { Id = i });
            }

            TestTracks.PushFrames(_recorder, 0.0, 0.25, 40);
            _recorder.Tick(5.0, 5.0);
            string id = _recorder.Request(5.0);
            _recorder.Flush();

            string directory = Path.Combine(_folder.Path, id);
            MomentManifest manifest = MomentBundle.Read(directory);
            Assert.IsTrue(File.Exists(Path.Combine(directory, "moment.json")));
            Assert.AreEqual(1, manifest.tracks.Count);
            Assert.AreEqual("telemetry.csv", manifest.tracks[0].file);
            Assert.AreEqual(manifest.tracks[0].rows, File.ReadAllLines(Path.Combine(directory, "telemetry.csv")).Length - 2,
                "the index counts the rows between the header and the footer");
            Assert.IsNotEmpty(manifest.frames);
            Assert.IsNotEmpty(manifest.sheets);
            foreach (MomentFrameEntry frame in manifest.frames)
            {
                Assert.IsTrue(File.Exists(Path.Combine(directory, frame.file)), frame.file);
            }

            foreach (MomentSheetEntry sheet in manifest.sheets)
            {
                Assert.IsTrue(File.Exists(Path.Combine(directory, sheet.file)), sheet.file);
            }

            Assert.IsEmpty(Directory.GetDirectories(_folder.Path, "*.incomplete"));
            Assert.AreEqual(-5f, manifest.frames[0].t, 1e-4f, "frame times count from the press");
            Assert.AreEqual("frames/f_-05.00.jpg", manifest.frames[0].file);
            Assert.IsTrue(manifest.frames.Exists(f => f.file == "frames/f_+01.50.jpg"));
        }

        [Test]
        public void TheSavedFrame_IsUprightAndNotBlack()
        {
            TestTracks.PushFrames(_recorder, 0.0, 0.25, 12);
            _recorder.Tick(2.0, 2.0);
            string id = _recorder.Request(2.0);
            _recorder.Flush();

            string directory = Path.Combine(_folder.Path, id);
            MomentManifest manifest = MomentBundle.Read(directory);
            foreach (string file in new[] { manifest.frames[0].file, manifest.sheets[0].file })
            {
                Texture2D texture = new(2, 2, TextureFormat.RGB24, false);
                try
                {
                    Assert.IsTrue(texture.LoadImage(File.ReadAllBytes(Path.Combine(directory, file))), file);
                    // Texture rows count from the bottom: the top of the picture is the last row.
                    Color top = texture.GetPixel(texture.width / 8, texture.height - 1 - texture.height / 40);
                    Color bottom = texture.GetPixel(texture.width / 8, texture.height / 40);
                    Assert.Greater(top.r, 0.5f, file + ": the red half is on top");
                    Assert.Greater(bottom.b, 0.5f, file + ": the blue half is below");
                }
                finally
                {
                    Object.DestroyImmediate(texture);
                }
            }
        }

        [Test]
        public void TheSavedFrame_KeepsTheSizeOfTheCapturedFrame()
        {
            TestTracks.PushFrames(_recorder, 0.0, 0.25, 4);
            _recorder.Tick(1.0, 1.0);
            string id = _recorder.Request(1.0);
            _recorder.Flush();

            string directory = Path.Combine(_folder.Path, id);
            MomentManifest manifest = MomentBundle.Read(directory);
            Texture2D texture = new(2, 2);
            try
            {
                texture.LoadImage(File.ReadAllBytes(Path.Combine(directory, manifest.frames[0].file)));
                Assert.AreEqual(32, texture.width);
                Assert.AreEqual(20, texture.height);
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
        }
    }
}
