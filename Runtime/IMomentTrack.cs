using System.IO;

namespace MomentCapsule
{
    /// One file of a moment that the host supplies: a window of its own data, written as a file.
    public interface IMomentTrack
    {
        /// The file's name inside the moment's folder.
        string FileName { get; }

        /// Copies the rows whose time lies in `[from, to]` on the host's clock. Main thread only.
        IMomentTrackSnapshot Snapshot(double from, double to);
    }

    /// A window of a track, independent of the live data, written on a worker thread: it touches
    /// no Unity object.
    public interface IMomentTrackSnapshot
    {
        int RowCount { get; }

        /// The time of the first and last row, or `NaN` when the window is empty.
        double FirstTime { get; }
        double LastTime { get; }

        void Write(Stream stream);
    }
}
