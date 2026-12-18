using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

namespace MomentCapsule
{
    /// Turns presses into moment folders. A plain class: the host's clock and the real clock are
    /// passed in, so EditMode tests drive it with fake ones. Main thread only; the files are
    /// written by a worker per moment.
    public sealed class MomentRecorder
    {
        private sealed class Pending
        {
            public string Id;
            public string CreatedUtc;
            public double Press;
            public double RealPress = double.NaN;
            public List<MomentInfo> Info = new();
        }

        private readonly MomentSettings _settings;
        private readonly Func<DateTime> _utcNow;
        private readonly List<IMomentTrack> _tracks = new();
        private readonly List<KeyValuePair<string, Func<string>>> _info = new();
        private readonly List<Pending> _pending = new();
        private readonly List<Task> _writing = new();
        private readonly ConcurrentQueue<MomentSaved> _done = new();
        private readonly HashSet<string> _issued = new();
        private double _realNow = double.NaN;
        private string _idSecond = string.Empty;
        private int _idCounter;

        public MomentRecorder(MomentSettings settings, Func<DateTime> utcNow = null)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
            Frames = new FrameRing(settings.FrameCapacity);
        }

        /// Raised on the main thread, from `Tick` or `Flush`, once a moment's files are closed
        /// (or writing them failed).
        public event Action<MomentSaved> Saved;

        /// Raised for a press on any recorder, with the moment's id: what an editor tool listens
        /// to without knowing which recorder the host built.
        public static event Action<string> AnyRequested;

        /// Raised with `Saved`, for any recorder.
        public static event Action<MomentSaved> AnySaved;

        /// Presses that wait for their window to end.
        public int PendingCount => _pending.Count;

        /// The screen frames the moments are cut from.
        internal FrameRing Frames { get; }

        public void AddTrack(IMomentTrack track)
        {
            _tracks.Add(track ?? throw new ArgumentNullException(nameof(track)));
        }

        /// Adds a key to every moment's index; `value` is read when the key is pressed.
        public void AddInfo(string key, Func<string> value)
        {
            _info.Add(new KeyValuePair<string, Func<string>>(key, value));
        }

        /// The press, at `now` on the host's clock. Returns the moment's id.
        public string Request(double now)
        {
            Pending request = new()
            {
                Id = NextId(),
                CreatedUtc = _utcNow().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
                Press = now,
                RealPress = _realNow,
            };
            foreach (KeyValuePair<string, Func<string>> pair in _info)
            {
                request.Info.Add(new MomentInfo { key = pair.Key, value = Read(pair.Value) });
            }

            _pending.Add(request);
            Announce(AnyRequested, request.Id);
            return request.Id;
        }

        /// Starts writing every press that is due: the host clock has passed its window, or twice
        /// the window has passed in real time (a paused or dead game). Raises `Saved` for moments
        /// whose files are closed.
        public void Tick(double now, double realNow)
        {
            _realNow = realNow;
            double realWait = 2.0 * _settings.SecondsAfter;
            for (int i = 0; i < _pending.Count; i++)
            {
                Pending request = _pending[i];
                if (double.IsNaN(request.RealPress))
                {
                    request.RealPress = realNow;
                }

                if (now >= request.Press + _settings.SecondsAfter || realNow - request.RealPress >= realWait)
                {
                    _pending.RemoveAt(i--);
                    Start(request);
                }
            }

            Drain();
        }

        /// Writes every pending press now with what the rings hold, waits for all writers and
        /// raises `Saved` for each.
        public void Flush()
        {
            foreach (Pending request in _pending)
            {
                Start(request);
            }

            _pending.Clear();
            Task[] running = _writing.ToArray();
            try
            {
                Task.WaitAll(running);
            }
            catch (AggregateException)
            {
                // A writer reports its failure through `Saved`.
            }

            Drain();
        }

        private void Start(Pending request)
        {
            BundleJob job;
            try
            {
                job = BuildJob(request);
            }
            catch (Exception e)
            {
                _done.Enqueue(new MomentSaved(request.Id, Path.Combine(_settings.ResolveOutputDirectory(), request.Id), e.Message));
                return;
            }

            _writing.Add(Task.Run(() => Execute(job)));
        }

        private BundleJob BuildJob(Pending request)
        {
            double from = request.Press - _settings.SecondsBefore;
            double to = request.Press + _settings.SecondsAfter;
            BundleJob job = new()
            {
                Id = request.Id,
                OutputDirectory = _settings.ResolveOutputDirectory(),
                Press = request.Press,
            };
            MomentManifest manifest = new()
            {
                id = request.Id,
                createdUtc = request.CreatedUtc,
                pressTime = request.Press,
                secondsBefore = _settings.SecondsBefore,
                secondsAfter = _settings.SecondsAfter,
                info = request.Info,
            };

            double first = double.PositiveInfinity;
            double last = double.NegativeInfinity;
            foreach (IMomentTrack track in _tracks)
            {
                IMomentTrackSnapshot snapshot = track is IPressAwareTrack aware
                    ? aware.Snapshot(from, to, request.Press)
                    : track.Snapshot(from, to);
                job.TrackSnapshots.Add(snapshot);
                job.TrackFiles.Add(Path.GetFileName(track.FileName));
                manifest.tracks.Add(new MomentTrackEntry
                {
                    file = Path.GetFileName(track.FileName),
                    rows = snapshot.RowCount,
                    summary = (snapshot as IMomentTrackSummary)?.Summary ?? string.Empty,
                });
                if (snapshot.RowCount > 0)
                {
                    first = Math.Min(first, snapshot.FirstTime);
                    last = Math.Max(last, snapshot.LastTime);
                }
            }

            Frames.CopyWindow(from, to, job.Frames);
            HashSet<string> names = new();
            foreach (CapturedFrame frame in job.Frames)
            {
                string file = MomentBundleWriter.FrameFileName(frame.Time - request.Press);
                while (!names.Add(file))
                {
                    file = file.Insert(file.Length - 4, "b");
                }

                job.FrameFiles.Add(file);
                manifest.frames.Add(new MomentFrameEntry { file = file, t = (float)(frame.Time - request.Press) });
                first = Math.Min(first, frame.Time);
                last = Math.Max(last, frame.Time);
            }

            job.Sheet = ContactSheet.Plan(job.Frames, request.Press, _settings.SheetColumns, _settings.SheetMaxFrames);
            if (job.Sheet != null)
            {
                job.SheetFile = MomentBundleWriter.SheetFileName;
                manifest.sheets.Add(new MomentSheetEntry
                {
                    file = job.SheetFile,
                    columns = job.Sheet.Columns,
                    cellWidth = job.Sheet.CellWidth,
                    cellHeight = job.Sheet.CellHeight,
                    times = new List<float>(job.Sheet.Times),
                });
            }

            bool any = !double.IsPositiveInfinity(first);
            manifest.windowStart = any ? Math.Max(from, first) : request.Press;
            manifest.windowEnd = any ? Math.Min(to, last) : request.Press;
            job.ManifestJson = JsonUtility.ToJson(manifest, true);
            job.Brief = MomentBrief.Build(manifest);
            return job;
        }

        private void Execute(BundleJob job)
        {
            MomentSaved result;
            try
            {
                result = new MomentSaved(job.Id, MomentBundleWriter.Write(job, Frames.Pool), null);
            }
            catch (Exception e)
            {
                result = new MomentSaved(job.Id, Path.Combine(job.OutputDirectory, job.Id), e.Message);
            }
            finally
            {
                foreach (CapturedFrame frame in job.Frames)
                {
                    Frames.Pool.Return(frame.Rgb);
                }
            }

            _done.Enqueue(result);
        }

        private void Drain()
        {
            _writing.RemoveAll(task => task.IsCompleted);
            while (_done.TryDequeue(out MomentSaved saved))
            {
                Saved?.Invoke(saved);
                Announce(AnySaved, saved);
            }
        }

        /// A listener that throws does not cost the moment.
        private static void Announce<T>(Action<T> listeners, T value)
        {
            try
            {
                listeners?.Invoke(value);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        /// `<utc seconds>_<nn>`, unique among the ids issued and the folders on disk.
        private string NextId()
        {
            string second = _utcNow().ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
            if (second != _idSecond)
            {
                _idSecond = second;
                _idCounter = 0;
            }

            string output = _settings.ResolveOutputDirectory();
            while (true)
            {
                string id = second + "_" + (++_idCounter).ToString("00", CultureInfo.InvariantCulture);
                if (!_issued.Contains(id)
                    && !Directory.Exists(Path.Combine(output, id))
                    && !Directory.Exists(Path.Combine(output, id + MomentBundle.IncompleteSuffix)))
                {
                    _issued.Add(id);
                    return id;
                }
            }
        }

        private static string Read(Func<string> value)
        {
            try
            {
                return value?.Invoke() ?? string.Empty;
            }
            catch (Exception e)
            {
                return "unavailable: " + e.Message;
            }
        }
    }
}
