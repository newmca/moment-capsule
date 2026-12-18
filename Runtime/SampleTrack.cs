using System;
using System.IO;
using System.Text;

namespace MomentCapsule
{
    /// Writes one row of a track as text.
    public delegate void RowWriter<T>(TextWriter writer, in T sample) where T : struct;

    /// Describes the rows of one snapshot in a line; `press` is on the host's clock.
    internal delegate string SummaryFunc<T>(T[] rows, double press) where T : struct;

    /// A ring of the host's samples, each with the host-clock time it was taken at, written as
    /// one text file: a header, a row per sample and an optional footer. `Append` runs on the main
    /// thread and allocates nothing; a snapshot copies its window out, so the worker that writes it
    /// never sees the ring change.
    public sealed class SampleTrack<T> : IMomentTrack, IPressAwareTrack where T : struct
    {
        private readonly T[] _samples;
        private readonly double[] _times;
        private readonly Action<TextWriter> _header;
        private readonly RowWriter<T> _row;
        private readonly Action<TextWriter> _footer;
        private readonly SummaryFunc<T> _summary;
        private int _next;
        private int _count;

        public SampleTrack(
            string fileName, int capacity, Action<TextWriter> header, RowWriter<T> row, Action<TextWriter> footer = null)
            : this(fileName, capacity, header, row, footer, null)
        {
        }

        /// A track whose snapshots, taken with a press time, describe their rows in one line.
        internal SampleTrack(
            string fileName,
            int capacity,
            Action<TextWriter> header,
            RowWriter<T> row,
            Action<TextWriter> footer,
            SummaryFunc<T> summary)
        {
            if (string.IsNullOrEmpty(fileName))
            {
                throw new ArgumentException("A track needs a file name.", nameof(fileName));
            }

            FileName = fileName;
            _samples = new T[Math.Max(1, capacity)];
            _times = new double[_samples.Length];
            _header = header;
            _row = row ?? throw new ArgumentNullException(nameof(row));
            _footer = footer;
            _summary = summary;
        }

        public string FileName { get; }

        /// The rows the ring holds now.
        public int Count => _count;

        /// Adds a sample taken at `time` on the host's clock, replacing the oldest when full.
        /// Times must not decrease.
        public void Append(double time, in T sample)
        {
            _samples[_next] = sample;
            _times[_next] = time;
            _next = (_next + 1) % _samples.Length;
            if (_count < _samples.Length)
            {
                _count++;
            }
        }

        public IMomentTrackSnapshot Snapshot(double from, double to)
        {
            return Copy(from, to, null);
        }

        IMomentTrackSnapshot IPressAwareTrack.Snapshot(double from, double to, double press)
        {
            return Copy(from, to, press);
        }

        private IMomentTrackSnapshot Copy(double from, double to, double? press)
        {
            int capacity = _samples.Length;
            int oldest = (_next - _count + capacity) % capacity;
            int first = -1;
            int rows = 0;
            for (int i = 0; i < _count; i++)
            {
                double time = _times[(oldest + i) % capacity];
                if (time > to)
                {
                    break;
                }

                if (time >= from)
                {
                    if (first < 0)
                    {
                        first = i;
                    }

                    rows++;
                }
            }

            T[] copy = new T[rows];
            double firstTime = double.NaN;
            double lastTime = double.NaN;
            for (int i = 0; i < rows; i++)
            {
                int at = (oldest + first + i) % capacity;
                copy[i] = _samples[at];
                lastTime = _times[at];
                if (i == 0)
                {
                    firstTime = lastTime;
                }
            }

            string summary = press.HasValue && _summary != null ? _summary(copy, press.Value) : string.Empty;
            return new Window(copy, firstTime, lastTime, summary, _header, _row, _footer);
        }

        private sealed class Window : IMomentTrackSnapshot, IMomentTrackSummary
        {
            private readonly T[] _rows;
            private readonly Action<TextWriter> _header;
            private readonly RowWriter<T> _row;
            private readonly Action<TextWriter> _footer;

            public Window(
                T[] rows, double firstTime, double lastTime, string summary,
                Action<TextWriter> header, RowWriter<T> row, Action<TextWriter> footer)
            {
                _rows = rows;
                FirstTime = firstTime;
                LastTime = lastTime;
                Summary = summary;
                _header = header;
                _row = row;
                _footer = footer;
            }

            public int RowCount => _rows.Length;
            public double FirstTime { get; }
            public double LastTime { get; }
            public string Summary { get; }

            public void Write(Stream stream)
            {
                using StreamWriter writer = new(stream, new UTF8Encoding(false), 65536, true);
                _header?.Invoke(writer);
                for (int i = 0; i < _rows.Length; i++)
                {
                    _row(writer, in _rows[i]);
                }

                _footer?.Invoke(writer);
                writer.Flush();
            }
        }
    }
}
