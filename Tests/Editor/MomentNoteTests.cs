using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace MomentCapsule.Tests
{
    public sealed class MomentNoteTests
    {
        private TestFolder _folder;
        private string _directory;

        [SetUp]
        public void SetUp()
        {
            _folder = new TestFolder();
            MomentRecorder recorder = new(
                new MomentSettings { OutputDirectory = _folder.Path });
            SampleTrack<Row> track = TestTracks.Make("telemetry.csv", 64);
            recorder.AddTrack(track);
            recorder.AddInfo("scene", () => "Slope");
            for (int i = 0; i < 10; i++)
            {
                track.Append(i, new Row { Id = i });
            }

            TestTracks.PushFrames(recorder, 0.0, 0.5, 8);
            recorder.Tick(4.0, 4.0);
            _directory = Path.Combine(_folder.Path, recorder.Request(4.0));
            recorder.Flush();
        }

        [TearDown]
        public void TearDown()
        {
            _folder.Dispose();
        }

        [Test]
        public void SetNote_KeepsEveryOtherField()
        {
            MomentManifest before = MomentBundle.Read(_directory);

            MomentBundle.SetNote(_directory, "the front let go\non the second root");

            MomentManifest after = MomentBundle.Read(_directory);
            Assert.AreEqual("the front let go\non the second root", after.note);
            before.note = after.note;
            Assert.AreEqual(JsonUtility.ToJson(before), JsonUtility.ToJson(after));
        }

        [Test]
        public void SetNote_SurvivesACrashBeforeTheCommit_AndWorksAgainAfterIt()
        {
            MomentBundle.SetNote(_directory, "first");
            string original = File.ReadAllText(Path.Combine(_directory, "moment.json"));

            Assert.Throws<IOException>(() =>
                MomentBundle.SetNote(_directory, "second", () => throw new IOException("power cut")));

            Assert.AreEqual(original, File.ReadAllText(Path.Combine(_directory, "moment.json")),
                "the index is whole after a crash mid-write");
            Assert.AreEqual("first", MomentBundle.Read(_directory).note);

            MomentBundle.SetNote(_directory, "third");
            Assert.AreEqual("third", MomentBundle.Read(_directory).note, "a leftover temp file does not block the next write");
        }

        private static MomentStretchNote Stretch(float from, float to, string text)
        {
            return new MomentStretchNote { from = from, to = to, text = text };
        }

        [Test]
        public void ANewBundle_HasAnEmptyNotesList()
        {
            MomentManifest manifest = MomentBundle.Read(_directory);

            Assert.IsNotNull(manifest.notes);
            Assert.IsEmpty(manifest.notes);
            StringAssert.Contains("\"notes\"", File.ReadAllText(Path.Combine(_directory, "moment.json")));
        }

        [Test]
        public void SetNotes_RoundTripsTheList_AndReplacesTheWholeOldOne()
        {
            MomentBundle.SetNotes(_directory, new[] { Stretch(-3f, -1.5f, "rear steps out"), Stretch(-2f, 0.5f, "overlaps the first") });

            List<MomentStretchNote> read = MomentBundle.Read(_directory).notes;
            Assert.AreEqual(2, read.Count);
            Assert.AreEqual(-3f, read[0].from);
            Assert.AreEqual(-1.5f, read[0].to);
            Assert.AreEqual("rear steps out", read[0].text);
            Assert.AreEqual(-2f, read[1].from);
            Assert.AreEqual("overlaps the first", read[1].text);

            MomentBundle.SetNotes(_directory, new[] { Stretch(1f, 2f, "only one") });
            Assert.AreEqual(1, MomentBundle.Read(_directory).notes.Count);
        }

        [Test]
        public void SetNotes_KeepsTheMomentNoteAndEveryOtherField()
        {
            MomentBundle.SetNote(_directory, "whole moment");
            MomentManifest before = MomentBundle.Read(_directory);

            MomentBundle.SetNotes(_directory, new[] { Stretch(-3f, -1.5f, "stretch") });

            MomentManifest after = MomentBundle.Read(_directory);
            Assert.AreEqual("whole moment", after.note);
            Assert.AreEqual(1, after.notes.Count);
            after.notes.Clear();
            Assert.AreEqual(JsonUtility.ToJson(before), JsonUtility.ToJson(after));
        }

        [Test]
        public void SetNote_KeepsTheStretchNotes()
        {
            MomentBundle.SetNotes(_directory, new[] { Stretch(-3f, -1.5f, "stretch") });

            MomentBundle.SetNote(_directory, "whole moment");

            MomentManifest after = MomentBundle.Read(_directory);
            Assert.AreEqual("whole moment", after.note);
            Assert.AreEqual(1, after.notes.Count);
            Assert.AreEqual("stretch", after.notes[0].text);
        }

        [Test]
        public void SetNotes_StoresAReversedStretchInOrder_AndDropsAnEmptyOne()
        {
            MomentBundle.SetNotes(_directory, new[]
            {
                Stretch(-1.5f, -3f, "picked backwards"),
                Stretch(0f, 1f, ""),
                Stretch(0f, 1f, "  \n\t "),
                Stretch(2f, 2f, "one frame"),
            });

            List<MomentStretchNote> read = MomentBundle.Read(_directory).notes;
            Assert.AreEqual(2, read.Count);
            Assert.AreEqual(-3f, read[0].from);
            Assert.AreEqual(-1.5f, read[0].to);
            Assert.AreEqual("picked backwards", read[0].text);
            Assert.AreEqual("one frame", read[1].text);
        }

        [Test]
        public void SetNotes_SurvivesACrashBeforeTheCommit()
        {
            MomentBundle.SetNotes(_directory, new[] { Stretch(-3f, -1.5f, "first") });
            string original = File.ReadAllText(Path.Combine(_directory, "moment.json"));

            Assert.Throws<IOException>(() => MomentBundle.SetNotes(
                _directory, new[] { Stretch(0f, 1f, "second") }, () => throw new IOException("power cut")));

            Assert.AreEqual(original, File.ReadAllText(Path.Combine(_directory, "moment.json")));
            MomentBundle.SetNotes(_directory, new[] { Stretch(0f, 1f, "third") });
            Assert.AreEqual("third", MomentBundle.Read(_directory).notes[0].text);
        }

        [Test]
        public void List_ReturnsFinishedMoments_NewestFirst_AndSkipsIncompleteFolders()
        {
            Directory.CreateDirectory(Path.Combine(_folder.Path, "20990101T000000Z_01.incomplete"));
            string older = Path.Combine(_folder.Path, "20200101T000000Z_01");
            Directory.CreateDirectory(older);
            File.WriteAllText(Path.Combine(older, "moment.json"), JsonUtility.ToJson(new MomentManifest { id = "20200101T000000Z_01" }));
            Directory.CreateDirectory(Path.Combine(_folder.Path, "stray"));

            var listing = MomentBundle.List(_folder.Path);

            Assert.AreEqual(2, listing.Count);
            Assert.AreEqual(_directory, listing[0].Directory);
            Assert.AreEqual(older, listing[1].Directory);
            Assert.AreEqual("20200101T000000Z_01", listing[1].Manifest.id);
        }
    }
}
