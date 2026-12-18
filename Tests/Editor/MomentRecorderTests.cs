using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace MomentCapsule.Tests
{
    public sealed class MomentRecorderTests
    {
        private TestFolder _folder;
        private MomentRecorder _recorder;
        private SampleTrack<Row> _track;
        private readonly List<MomentSaved> _saved = new();
        private DateTime _utc = new(2026, 12, 18, 14, 35, 50, DateTimeKind.Utc);

        [SetUp]
        public void SetUp()
        {
            _folder = new TestFolder();
            _saved.Clear();
            _recorder = new MomentRecorder(
                new MomentSettings { SecondsBefore = 8f, SecondsAfter = 2f, OutputDirectory = _folder.Path },
                () => _utc);
            _track = TestTracks.Make("telemetry.csv", 512);
            _recorder.AddTrack(_track);
            _recorder.Saved += _saved.Add;
            for (int i = 0; i <= 40; i++)
            {
                _track.Append(i * 0.5, new Row { Id = i });
            }
        }

        [TearDown]
        public void TearDown()
        {
            _recorder.Flush();
            _folder.Dispose();
        }

        [Test]
        public void ARequest_IsDueWhenTheHostClockPassesThePressPlusSecondsAfter()
        {
            _recorder.Tick(5.0, 5.0);
            _recorder.Request(5.0);

            _recorder.Tick(6.9, 6.9);
            Assert.AreEqual(1, _recorder.PendingCount, "1.9 s after the press is not due");

            _recorder.Tick(7.0, 7.0);
            Assert.AreEqual(0, _recorder.PendingCount, "2 s after the press is due");
            _recorder.Flush();
            Assert.AreEqual(1, _saved.Count);
            Assert.IsTrue(_saved[0].Success, _saved[0].Error);
        }

        [Test]
        public void ARequest_IsDueOnRealTime_WhenTheHostClockStops()
        {
            _recorder.Tick(10.0, 100.0);
            _recorder.Request(10.0);

            _recorder.Tick(10.0, 103.9);
            Assert.AreEqual(1, _recorder.PendingCount, "a paused game under twice SecondsAfter of real time waits");

            _recorder.Tick(10.0, 104.0);
            Assert.AreEqual(0, _recorder.PendingCount, "twice SecondsAfter of real time saves it");
            _recorder.Flush();
            Assert.AreEqual(1, _saved.Count);
        }

        [Test]
        public void Flush_SavesAPendingPress_AndRaisesSavedOnTheCallingThread()
        {
            _recorder.Tick(5.0, 5.0);
            string id = _recorder.Request(5.0);

            _recorder.Flush();

            Assert.AreEqual(0, _recorder.PendingCount);
            Assert.AreEqual(1, _saved.Count);
            Assert.AreEqual(id, _saved[0].Id);
            Assert.AreEqual(Path.Combine(_folder.Path, id), _saved[0].Directory);
            Assert.IsTrue(File.Exists(Path.Combine(_saved[0].Directory, "moment.json")));
        }

        [Test]
        public void TwoPressesInsideOneWindow_GiveTwoBundles()
        {
            _recorder.Tick(5.0, 5.0);
            string first = _recorder.Request(5.0);
            _recorder.Tick(6.0, 6.0);
            string second = _recorder.Request(6.0);

            _recorder.Tick(8.5, 8.5);
            _recorder.Flush();

            Assert.AreNotEqual(first, second);
            Assert.AreEqual(2, _saved.Count);
            Assert.IsTrue(Directory.Exists(Path.Combine(_folder.Path, first)));
            Assert.IsTrue(Directory.Exists(Path.Combine(_folder.Path, second)));
            MomentManifest one = MomentBundle.Read(Path.Combine(_folder.Path, first));
            MomentManifest two = MomentBundle.Read(Path.Combine(_folder.Path, second));
            Assert.AreEqual(5.0, one.pressTime);
            Assert.AreEqual(6.0, two.pressTime);
        }

        [Test]
        public void Ids_AreUniqueWithinOneSecond_AndSkipFoldersAlreadyOnDisk()
        {
            Directory.CreateDirectory(Path.Combine(_folder.Path, "20261218T143550Z_01"));

            List<string> ids = new();
            for (int i = 0; i < 5; i++)
            {
                ids.Add(_recorder.Request(5.0));
            }

            CollectionAssert.AllItemsAreUnique(ids);
            foreach (string id in ids)
            {
                StringAssert.IsMatch(@"^20261218T143550Z_\d\d$", id);
            }

            Assert.AreEqual("20261218T143550Z_02", ids[0], "the folder already on disk keeps its id");

            _utc = _utc.AddSeconds(1);
            StringAssert.StartsWith("20261218T143551Z_01", _recorder.Request(5.0), "a new second starts again at 01");
        }

        [Test]
        public void ARequest_ReadsItsInfoWhenPressed_NotWhenWritten()
        {
            string value = "before";
            _recorder.AddInfo("scene", () => value);
            _recorder.Tick(5.0, 5.0);
            string id = _recorder.Request(5.0);
            value = "after";

            _recorder.Flush();

            MomentManifest manifest = MomentBundle.Read(Path.Combine(_folder.Path, id));
            Assert.AreEqual(1, manifest.info.Count);
            Assert.AreEqual("scene", manifest.info[0].key);
            Assert.AreEqual("before", manifest.info[0].value);
        }
    }
}
