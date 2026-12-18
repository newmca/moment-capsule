using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace MomentCapsule.Tests
{
    public sealed class BuiltInTrackTests
    {
        private static LogSample Message(double time, LogType type, string message, string stack = "")
        {
            return new LogSample { Time = time, Type = type, Message = message, Stack = stack };
        }

        private static string SummaryOf(IMomentTrackSnapshot snapshot)
        {
            return (snapshot as IMomentTrackSummary)?.Summary ?? string.Empty;
        }

        [Test]
        public void TheLogTrack_LeavesOutRowsOutsideTheWindow()
        {
            SampleTrack<LogSample> track = BuiltInTracks.Log(16);
            track.Append(1.0, Message(1.0, LogType.Log, "early"));
            track.Append(5.0, Message(5.0, LogType.Log, "inside"));
            track.Append(9.0, Message(9.0, LogType.Log, "late"));

            IMomentTrackSnapshot snapshot = track.Snapshot(2.0, 8.0);
            string[] lines = TestTracks.Lines(snapshot);

            Assert.AreEqual(1, snapshot.RowCount);
            Assert.AreEqual(2, lines.Length);
            Assert.AreEqual("t,type,message,stack", lines[0]);
            StringAssert.Contains("inside", lines[1]);
        }

        [Test]
        public void TheLogTrack_WritesOneQuotedLinePerMessage()
        {
            SampleTrack<LogSample> track = BuiltInTracks.Log(16);
            track.Append(1.5, Message(1.5, LogType.Warning, "say \"hi\"\nsecond\r\nthird", "at A()\nat B()"));
            track.Append(2.0, Message(2.0, LogType.Error, "plain, with comma"));

            string[] lines = TestTracks.Lines(track.Snapshot(0.0, 10.0));

            Assert.AreEqual(3, lines.Length, "a newline inside a message does not start a row");
            Assert.AreEqual("1.500,Warning,\"say \"\"hi\"\"\\nsecond\\nthird\",\"at A()\"", lines[1]);
            Assert.AreEqual("2.000,Error,\"plain, with comma\",\"\"", lines[2]);
        }

        [Test]
        public void TheLogTrack_KeepsTheNewestRows_WhenFull()
        {
            SampleTrack<LogSample> track = BuiltInTracks.Log(2);
            for (int i = 0; i < 4; i++)
            {
                track.Append(i, Message(i, LogType.Log, "m" + i));
            }

            string[] lines = TestTracks.Lines(track.Snapshot(0.0, 10.0));

            Assert.AreEqual(3, lines.Length);
            StringAssert.Contains("m2", lines[1]);
            StringAssert.Contains("m3", lines[2]);
        }

        [Test]
        public void TheLogSummary_CountsErrorsWarningsAndMessages()
        {
            SampleTrack<LogSample> track = BuiltInTracks.Log(16);
            track.Append(1.0, Message(1.0, LogType.Error, "a"));
            track.Append(2.0, Message(2.0, LogType.Exception, "b"));
            track.Append(3.0, Message(3.0, LogType.Assert, "c"));
            track.Append(4.0, Message(4.0, LogType.Warning, "d"));
            track.Append(5.0, Message(5.0, LogType.Log, "e"));
            track.Append(6.0, Message(6.0, LogType.Log, "f"));
            track.Append(20.0, Message(20.0, LogType.Error, "outside"));

            string summary = SummaryOf(((IPressAwareTrack)track).Snapshot(0.0, 10.0, 5.0));

            Assert.AreEqual("3 errors, 1 warning, 6 messages", summary);
        }

        [Test]
        public void TheLogSummary_UsesTheSingularForOne()
        {
            SampleTrack<LogSample> track = BuiltInTracks.Log(16);
            track.Append(1.0, Message(1.0, LogType.Error, "a"));
            track.Append(2.0, Message(2.0, LogType.Warning, "b"));
            track.Append(3.0, Message(3.0, LogType.Warning, "c"));

            Assert.AreEqual("1 error, 2 warnings, 3 messages", SummaryOf(((IPressAwareTrack)track).Snapshot(0.0, 10.0, 5.0)));
            Assert.AreEqual("0 errors, 0 warnings, 0 messages", SummaryOf(((IPressAwareTrack)track).Snapshot(50.0, 60.0, 55.0)));
        }

        [Test]
        public void TheFrameTimeTrack_WritesTimeAndMilliseconds()
        {
            SampleTrack<FrameSample> track = BuiltInTracks.FrameTimes(16);
            track.Append(1.0, new FrameSample { Time = 1.0, DtMs = 16.667f });

            string[] lines = TestTracks.Lines(track.Snapshot(0.0, 10.0));

            Assert.AreEqual("t,dt_ms", lines[0]);
            Assert.AreEqual("1.000,16.67", lines[1]);
        }

        [Test]
        public void AppendingAFrameTime_DoesNotAllocate()
        {
            SampleTrack<FrameSample> track = BuiltInTracks.FrameTimes(8);
            track.Append(0.0, new FrameSample { Time = 0.0, DtMs = 1f });

            long before = System.GC.GetAllocatedBytesForCurrentThread();
            for (int i = 1; i < 100; i++)
            {
                track.Append(i, new FrameSample { Time = i, DtMs = 16f });
            }

            Assert.AreEqual(0, System.GC.GetAllocatedBytesForCurrentThread() - before);
        }

        [Test]
        public void TheFrameTimeSummary_ReportsTheMedianAndTheSlowestRelativeToThePress()
        {
            SampleTrack<FrameSample> track = BuiltInTracks.FrameTimes(16);
            track.Append(-3.0, new FrameSample { Time = -3.0, DtMs = 16f });
            track.Append(-2.0, new FrameSample { Time = -2.0, DtMs = 17f });
            track.Append(-1.5, new FrameSample { Time = -1.5, DtMs = 50f });

            string summary = SummaryOf(((IPressAwareTrack)track).Snapshot(-10.0, 10.0, 0.0));

            Assert.AreEqual("3 frames, median 17.0 ms, slowest 50.0 ms at -1.50 s", summary);
        }

        [Test]
        public void TheFrameTimeSummary_TakesTheMiddleOfTwo_AndTimesAfterThePressAreSigned()
        {
            SampleTrack<FrameSample> track = BuiltInTracks.FrameTimes(16);
            double[] times = { 101.0, 102.0, 103.0, 104.0 };
            float[] dts = { 30f, 10f, 20f, 80f };
            for (int i = 0; i < times.Length; i++)
            {
                track.Append(times[i], new FrameSample { Time = times[i], DtMs = dts[i] });
            }

            string summary = SummaryOf(((IPressAwareTrack)track).Snapshot(100.0, 110.0, 103.5));

            Assert.AreEqual("4 frames, median 25.0 ms, slowest 80.0 ms at +0.50 s", summary);
        }

        [Test]
        public void TheFrameTimeSummary_IgnoresRowsOutsideTheWindow_AndNamesAnEmptyOne()
        {
            SampleTrack<FrameSample> track = BuiltInTracks.FrameTimes(16);
            track.Append(1.0, new FrameSample { Time = 1.0, DtMs = 500f });
            track.Append(5.0, new FrameSample { Time = 5.0, DtMs = 16f });

            Assert.AreEqual(
                "1 frame, median 16.0 ms, slowest 16.0 ms at 0.00 s",
                SummaryOf(((IPressAwareTrack)track).Snapshot(2.0, 8.0, 5.0)));
            Assert.AreEqual("0 frames", SummaryOf(((IPressAwareTrack)track).Snapshot(20.0, 30.0, 25.0)));
        }

        [Test]
        public void ASampleTrack_ReportsNoSummary()
        {
            SampleTrack<Row> track = TestTracks.Make("telemetry.csv", 8);
            track.Append(1.0, new Row { Id = 1 });

            Assert.AreEqual(string.Empty, SummaryOf(track.Snapshot(0.0, 2.0)));
        }

        [Test]
        public void ASavedMoment_CarriesTheSummaryInItsIndexAndBrief()
        {
            using TestFolder folder = new();
            MomentRecorder recorder = new(new MomentSettings { OutputDirectory = folder.Path });
            SampleTrack<FrameSample> frameTimes = BuiltInTracks.FrameTimes(64);
            SampleTrack<Row> plain = TestTracks.Make("telemetry.csv", 64);
            recorder.AddTrack(frameTimes);
            recorder.AddTrack(plain);
            for (int i = 0; i < 6; i++)
            {
                frameTimes.Append(i, new FrameSample { Time = i, DtMs = i == 2 ? 40f : 10f });
                plain.Append(i, new Row { Id = i });
            }

            recorder.Tick(4.0, 4.0);
            string directory = Path.Combine(folder.Path, recorder.Request(4.0));
            recorder.Flush();

            MomentManifest manifest = MomentBundle.Read(directory);
            Assert.AreEqual(BuiltInTracks.FrameTimesFileName, manifest.tracks[0].file);
            Assert.AreEqual("6 frames, median 10.0 ms, slowest 40.0 ms at -2.00 s", manifest.tracks[0].summary);
            Assert.AreEqual(string.Empty, manifest.tracks[1].summary);
            StringAssert.Contains(manifest.tracks[0].summary, File.ReadAllText(Path.Combine(directory, MomentBundle.BriefFileName)));
            Assert.IsTrue(File.Exists(Path.Combine(directory, BuiltInTracks.FrameTimesFileName)));
        }

        [Test]
        public void TheTrackSummary_RoundTripsThroughJson()
        {
            MomentManifest manifest = new();
            manifest.tracks.Add(new MomentTrackEntry { file = "log.csv", rows = 3, summary = "1 error, 0 warnings, 3 messages" });

            MomentManifest read = JsonUtility.FromJson<MomentManifest>(JsonUtility.ToJson(manifest, true));

            Assert.AreEqual("1 error, 0 warnings, 3 messages", read.tracks[0].summary);
        }

        [Test]
        public void TheNewSwitches_AreOnByDefault_AndRoundTripThroughJson()
        {
            MomentSettings defaults = new();
            MomentSettings saved = new() { CaptureLog = false, CaptureFrameTimes = false };
            MomentSettings loaded = new();

            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(saved), loaded);

            Assert.IsTrue(defaults.CaptureLog);
            Assert.IsTrue(defaults.CaptureFrameTimes);
            Assert.IsFalse(loaded.CaptureLog);
            Assert.IsFalse(loaded.CaptureFrameTimes);
        }

        [Test]
        public void TheFrameTimeCapacity_CoversTheWholeWindowAtTwoHundredFortyFramesASecond()
        {
            MomentSettings settings = new() { SecondsBefore = 3f, SecondsAfter = 1f };

            Assert.GreaterOrEqual(settings.FrameTimeCapacity, (3 + 1) * 240);
            settings.SecondsBefore = 10f;
            Assert.GreaterOrEqual(settings.FrameTimeCapacity, (10 + 1) * 240);
        }
    }
}
