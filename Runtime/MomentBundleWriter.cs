using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace MomentCapsule
{
    /// Everything one moment needs to be written, copied out of live state, so a worker thread
    /// writes it without touching a Unity object or the rings.
    internal sealed class BundleJob
    {
        public string Id;
        public string OutputDirectory;
        public string ManifestJson;
        public string Brief;
        public double Press;
        public List<IMomentTrackSnapshot> TrackSnapshots = new();
        public List<string> TrackFiles = new();
        public List<CapturedFrame> Frames = new();
        public List<string> FrameFiles = new();
        public SheetPlan Sheet;
        public string SheetFile;
    }

    /// Writes a job into `<id>.incomplete/` and renames the folder when every file is closed.
    internal static class MomentBundleWriter
    {
        public const string SheetFileName = "sheet.png";
        public const string FramesFolder = "frames";
        private const int JpgQuality = 85;

        /// The file name of a frame `seconds` from the press: `frames/f_-08.00.jpg`, `frames/f_+01.50.jpg`.
        public static string FrameFileName(double seconds)
        {
            double rounded = Math.Round(seconds, 2, MidpointRounding.AwayFromZero);
            return FramesFolder + "/f_" + (rounded < 0 ? "-" : "+")
                + Math.Abs(rounded).ToString("00.00", CultureInfo.InvariantCulture) + ".jpg";
        }

        /// Copies `width` x `height` RGB rows into `target` in reverse order. The frames and the
        /// sheet are held top row first; the encoders read the first row as the bottom of the picture.
        internal static void FlipRows(byte[] source, byte[] target, int width, int height)
        {
            int stride = width * 3;
            for (int y = 0; y < height; y++)
            {
                Buffer.BlockCopy(source, y * stride, target, (height - 1 - y) * stride, stride);
            }
        }

        /// Writes the bundle; returns the finished folder. Throws on any failure and leaves the
        /// `.incomplete` folder for inspection.
        public static string Write(BundleJob job, BytePool pool)
        {
            string building = Path.Combine(job.OutputDirectory, job.Id + MomentBundle.IncompleteSuffix);
            string finished = Path.Combine(job.OutputDirectory, job.Id);
            Directory.CreateDirectory(building);

            for (int i = 0; i < job.TrackSnapshots.Count; i++)
            {
                using FileStream stream = new(
                    Path.Combine(building, job.TrackFiles[i]), FileMode.Create, FileAccess.Write, FileShare.Read);
                job.TrackSnapshots[i].Write(stream);
            }

            if (job.Frames.Count > 0)
            {
                Directory.CreateDirectory(Path.Combine(building, FramesFolder));
            }

            for (int i = 0; i < job.Frames.Count; i++)
            {
                CapturedFrame frame = job.Frames[i];
                byte[] bottomUp = pool.Rent(frame.Rgb.Length);
                byte[] jpg;
                try
                {
                    FlipRows(frame.Rgb, bottomUp, frame.Width, frame.Height);
                    jpg = ImageConversion.EncodeArrayToJPG(
                        bottomUp, GraphicsFormat.R8G8B8_SRGB, (uint)frame.Width, (uint)frame.Height, 0, JpgQuality);
                }
                finally
                {
                    pool.Return(bottomUp);
                }

                File.WriteAllBytes(Path.Combine(building, job.FrameFiles[i]), jpg);
            }

            if (job.Sheet != null)
            {
                byte[] topDown = ContactSheet.Render(job.Sheet, job.Frames);
                byte[] rgb = new byte[topDown.Length];
                FlipRows(topDown, rgb, job.Sheet.Width, job.Sheet.Height);
                byte[] png = ImageConversion.EncodeArrayToPNG(
                    rgb, GraphicsFormat.R8G8B8_SRGB, (uint)job.Sheet.Width, (uint)job.Sheet.Height);
                File.WriteAllBytes(Path.Combine(building, job.SheetFile), png);
            }

            File.WriteAllText(Path.Combine(building, MomentBundle.BriefFileName), job.Brief);
            File.WriteAllText(Path.Combine(building, MomentBundle.ManifestFileName), job.ManifestJson);
            Directory.Move(building, finished);
            return finished;
        }
    }
}
