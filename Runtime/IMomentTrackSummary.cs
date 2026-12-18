namespace MomentCapsule
{
    /// Implemented by a snapshot that can describe its rows in one short line. The line goes
    /// into the moment's index and brief; a snapshot without it is listed by its row count only.
    public interface IMomentTrackSummary
    {
        /// One line, or empty for none.
        string Summary { get; }
    }

    /// A track whose summary needs the press time: it reads "slowest frame at -1.9 s" rather
    /// than a time on the host's clock.
    internal interface IPressAwareTrack : IMomentTrack
    {
        /// Like `Snapshot(from, to)`, with `press` on the host's clock for the summary.
        IMomentTrackSnapshot Snapshot(double from, double to, double press);
    }
}
