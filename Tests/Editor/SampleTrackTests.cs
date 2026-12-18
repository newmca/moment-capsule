using System;
using NUnit.Framework;
using UnityEngine.Profiling;

namespace MomentCapsule.Tests
{
    public sealed class SampleTrackTests
    {
        /// The ring holds the last ten rows after twenty-five appends; a window returns the rows
        /// inside it, ends included, oldest first.
        [Test]
        public void Snapshot_ReturnsExactlyTheRowsInsideTheWindow_InOrder_AfterTheRingHasWrapped()
        {
            SampleTrack<Row> track = TestTracks.Make("t.csv", 10);
            for (int i = 0; i < 25; i++)
            {
                track.Append(i, new Row { Id = i });
            }

            IMomentTrackSnapshot inside = track.Snapshot(17, 20);
            Assert.AreEqual(4, inside.RowCount);
            Assert.AreEqual(17d, inside.FirstTime);
            Assert.AreEqual(20d, inside.LastTime);
            Assert.AreEqual(new[] { "id", "17", "18", "19", "20", "# end" }, TestTracks.Lines(inside));

            IMomentTrackSnapshot overlapsTheOldEnd = track.Snapshot(0, 16);
            Assert.AreEqual(new[] { "id", "15", "16", "# end" }, TestTracks.Lines(overlapsTheOldEnd),
                "rows the ring dropped are gone, not zero rows");

            IMomentTrackSnapshot empty = track.Snapshot(100, 200);
            Assert.AreEqual(0, empty.RowCount);
            Assert.IsTrue(double.IsNaN(empty.FirstTime) && double.IsNaN(empty.LastTime));
            Assert.AreEqual(new[] { "id", "# end" }, TestTracks.Lines(empty), "an empty window still has its header and footer");
        }

        [Test]
        public void Snapshot_IsIndependentOfRowsAppendedAfterIt()
        {
            SampleTrack<Row> track = TestTracks.Make("t.csv", 4);
            track.Append(0, new Row { Id = 0 });
            track.Append(1, new Row { Id = 1 });
            IMomentTrackSnapshot snapshot = track.Snapshot(0, 10);
            for (int i = 2; i < 12; i++)
            {
                track.Append(i, new Row { Id = i });
            }

            Assert.AreEqual(new[] { "id", "0", "1", "# end" }, TestTracks.Lines(snapshot));
        }

        [Test]
        public void Append_AllocatesNothing()
        {
            SampleTrack<Row> track = TestTracks.Make("t.csv", 128);
            for (int i = 0; i < 300; i++)
            {
                track.Append(i, new Row { Id = i });
            }

            // The instrument can fail: an allocating loop must register.
            long probeBefore = Profiler.GetMonoUsedSizeLong();
            byte[][] kept = new byte[4][];
            for (int i = 0; i < kept.Length; i++)
            {
                kept[i] = new byte[1 << 20];
            }

            Assert.Greater(Profiler.GetMonoUsedSizeLong() - probeBefore, 0L, "the allocation counter does not count");
            Assert.NotNull(kept[0]);

            long before = Profiler.GetMonoUsedSizeLong();
            for (int i = 300; i < 200300; i++)
            {
                track.Append(i, new Row { Id = i });
            }

            long grown = Profiler.GetMonoUsedSizeLong() - before;
            GC.KeepAlive(kept);
            Assert.LessOrEqual(grown, 0L, "Append grew the heap");
        }
    }
}
