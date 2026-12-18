using System;
using System.Globalization;
using UnityEngine;

namespace MomentCapsule
{
    /// The one-line descriptions the built-in tracks give of their rows.
    internal static class TrackSummaries
    {
        /// `412 frames, median 16.7 ms, slowest 50.2 ms at -1.93 s`; the time is seconds from `press`.
        public static string FrameTimes(FrameSample[] rows, double press)
        {
            if (rows.Length == 0)
            {
                return "0 frames";
            }

            float[] sorted = new float[rows.Length];
            int slowest = 0;
            for (int i = 0; i < rows.Length; i++)
            {
                sorted[i] = rows[i].DtMs;
                if (rows[i].DtMs > rows[slowest].DtMs)
                {
                    slowest = i;
                }
            }

            Array.Sort(sorted);
            int middle = sorted.Length / 2;
            float median = sorted.Length % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) * 0.5f;
            return Count(rows.Length, "frame") + ", median " + Milliseconds(median)
                + ", slowest " + Milliseconds(rows[slowest].DtMs) + " at " + Seconds(rows[slowest].Time - press);
        }

        /// `2 errors, 1 warning, 14 messages`: errors are errors, exceptions and failed asserts.
        public static string Log(LogSample[] rows, double press)
        {
            int errors = 0;
            int warnings = 0;
            foreach (LogSample row in rows)
            {
                if (row.Type == LogType.Warning)
                {
                    warnings++;
                }
                else if (row.Type != LogType.Log)
                {
                    errors++;
                }
            }

            return Count(errors, "error") + ", " + Count(warnings, "warning") + ", " + Count(rows.Length, "message");
        }

        private static string Count(int count, string noun)
        {
            return count.ToString(CultureInfo.InvariantCulture) + " " + noun + (count == 1 ? string.Empty : "s");
        }

        private static string Milliseconds(float value)
        {
            return value.ToString("0.0", CultureInfo.InvariantCulture) + " ms";
        }

        private static string Seconds(double value)
        {
            return value.ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture) + " s";
        }
    }
}
