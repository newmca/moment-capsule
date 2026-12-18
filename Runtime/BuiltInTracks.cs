using System.Globalization;
using System.IO;
using UnityEngine;

namespace MomentCapsule
{
    /// One console message.
    internal struct LogSample
    {
        public double Time;
        public LogType Type;
        public string Message;
        public string Stack;
    }

    /// One rendered frame's duration.
    internal struct FrameSample
    {
        public double Time;
        public float DtMs;
    }

    /// The tracks the capsule keeps without host code.
    internal static class BuiltInTracks
    {
        public const string LogFileName = "log.csv";
        public const string FrameTimesFileName = "frametimes.csv";
        public const int LogCapacity = 512;

        /// The console messages, one row each: time, type, message and the first line of the
        /// stack trace. Newlines inside a message are written as the two characters `\n`, so a
        /// row is always one line.
        public static SampleTrack<LogSample> Log(int capacity = LogCapacity)
        {
            return new SampleTrack<LogSample>(
                LogFileName,
                capacity,
                writer => writer.Write("t,type,message,stack\n"),
                WriteLogRow,
                null,
                TrackSummaries.Log);
        }

        /// The duration of every rendered frame: time on the host's clock and milliseconds.
        public static SampleTrack<FrameSample> FrameTimes(int capacity)
        {
            return new SampleTrack<FrameSample>(
                FrameTimesFileName,
                capacity,
                writer => writer.Write("t,dt_ms\n"),
                WriteFrameRow,
                null,
                TrackSummaries.FrameTimes);
        }

        private static void WriteLogRow(TextWriter writer, in LogSample sample)
        {
            writer.Write(sample.Time.ToString("F3", CultureInfo.InvariantCulture));
            writer.Write(',');
            writer.Write(sample.Type.ToString());
            writer.Write(',');
            WriteQuoted(writer, sample.Message, false);
            writer.Write(',');
            WriteQuoted(writer, sample.Stack, true);
            writer.Write('\n');
        }

        private static void WriteFrameRow(TextWriter writer, in FrameSample sample)
        {
            writer.Write(sample.Time.ToString("F3", CultureInfo.InvariantCulture));
            writer.Write(',');
            writer.Write(sample.DtMs.ToString("F2", CultureInfo.InvariantCulture));
            writer.Write('\n');
        }

        /// A CSV field in double quotes, quotes doubled, line breaks written as `\n`. With
        /// `firstLineOnly`, nothing after the first line break is written.
        private static void WriteQuoted(TextWriter writer, string text, bool firstLineOnly)
        {
            writer.Write('"');
            for (int i = 0; text != null && i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\r' || c == '\n')
                {
                    if (firstLineOnly)
                    {
                        break;
                    }

                    writer.Write("\\n");
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                    {
                        i++;
                    }
                }
                else if (c == '"')
                {
                    writer.Write("\"\"");
                }
                else
                {
                    writer.Write(c);
                }
            }

            writer.Write('"');
        }
    }
}
