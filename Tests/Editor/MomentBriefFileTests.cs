using System.Collections.Generic;
using System.IO;
using NUnit.Framework;

namespace MomentCapsule.Tests
{
    /// `moment.md` on disk: written with the moment, rewritten with each note.
    public sealed class MomentBriefFileTests
    {
        private TestFolder _folder;
        private string _directory;

        [SetUp]
        public void SetUp()
        {
            _folder = new TestFolder();
            MomentRecorder recorder = new(new MomentSettings { OutputDirectory = _folder.Path });
            recorder.AddTrack(TestTracks.Make("telemetry.csv", 64));
            recorder.AddInfo("scene", () => "Harbour");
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

        private string BriefPath => Path.Combine(_directory, MomentBundle.BriefFileName);

        [Test]
        public void ASavedMoment_HoldsTheBriefOfItsIndex()
        {
            Assert.IsTrue(File.Exists(BriefPath));
            Assert.AreEqual(MomentBrief.Build(MomentBundle.Read(_directory)), File.ReadAllText(BriefPath));
            StringAssert.Contains("scene: Harbour", File.ReadAllText(BriefPath));
        }

        [Test]
        public void SetNote_RewritesTheBrief()
        {
            MomentBundle.SetNote(_directory, "the car drifted wide");

            StringAssert.Contains("the car drifted wide", File.ReadAllText(BriefPath));
            Assert.AreEqual(MomentBrief.Build(MomentBundle.Read(_directory)), File.ReadAllText(BriefPath));
            Assert.IsFalse(File.Exists(BriefPath + ".tmp"), "no temporary file is left");
        }

        [Test]
        public void SetNotes_RewritesTheBrief()
        {
            MomentBundle.SetNotes(_directory, new List<MomentStretchNote>
            {
                new() { from = -1.5f, to = -0.5f, text = "late braking" },
            });

            string brief = File.ReadAllText(BriefPath);
            StringAssert.Contains("late braking", brief);
            StringAssert.Contains("frames/f_-01.50.jpg", brief);
            Assert.AreEqual(MomentBrief.Build(MomentBundle.Read(_directory)), brief);
        }

        [Test]
        public void SetNote_WritesTheBrief_OfAMomentThatHasNone()
        {
            File.Delete(BriefPath);

            MomentBundle.SetNote(_directory, "late note");

            StringAssert.Contains("late note", File.ReadAllText(BriefPath));
        }
    }
}
