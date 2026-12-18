using System;
using System.IO;
using UnityEngine;

namespace MomentCapsule.Tests
{
    /// A scratch folder under the editor's cache path (on disk, not the RAM-backed temp path),
    /// deleted on dispose.
    internal sealed class TestFolder : IDisposable
    {
        public TestFolder()
        {
            Path = System.IO.Path.Combine(
                Application.temporaryCachePath, "moment-capsule-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            try
            {
                Directory.Delete(Path, true);
            }
            catch (IOException)
            {
                // A scratch folder left behind is harmless.
            }
        }
    }

    internal struct Row
    {
        public int Id;
    }

    internal static class TestTracks
    {
        public static SampleTrack<Row> Make(string fileName, int capacity)
        {
            return new SampleTrack<Row>(
                fileName,
                capacity,
                writer => writer.Write("id\n"),
                (TextWriter writer, in Row row) =>
                {
                    writer.Write(row.Id);
                    writer.Write('\n');
                },
                writer => writer.Write("# end\n"));
        }

        public static string[] Lines(IMomentTrackSnapshot snapshot)
        {
            using MemoryStream stream = new();
            snapshot.Write(stream);
            return System.Text.Encoding.UTF8.GetString(stream.ToArray()).Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
        }

        /// Frames of one colour, `count` of them from `first` in steps of `step` seconds.
        public static void PushFrames(MomentRecorder recorder, double first, double step, int count)
        {
            byte[] rgb = SplitImage(32, 20);
            for (int i = 0; i < count; i++)
            {
                recorder.Frames.Push(first + i * step, 32, 20, rgb);
            }
        }

        /// An image whose upper half is red and lower half blue, rows top first.
        public static byte[] SplitImage(int width, int height)
        {
            byte[] rgb = new byte[width * height * 3];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int at = (y * width + x) * 3;
                    bool top = y < height / 2;
                    rgb[at] = (byte)(top ? 230 : 20);
                    rgb[at + 1] = 20;
                    rgb[at + 2] = (byte)(top ? 20 : 230);
                }
            }

            return rgb;
        }
    }
}
