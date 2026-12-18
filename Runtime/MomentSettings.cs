using System;
using System.IO;
using UnityEngine;

namespace MomentCapsule
{
    /// How much of a session one moment keeps and where it is written. A plain data class: the
    /// editor settings file stores it as JSON, and a player build uses the defaults.
    [Serializable]
    public sealed class MomentSettings
    {
        /// The widest side of a contact sheet: the size an image reader keeps without shrinking.
        public const int SheetMaxSide = 1568;

        public const string FileName = "MomentCapsule.json";

        /// Frames per second the frame-time track is sized for.
        private const float FrameTimeRate = 240f;

        /// Seconds kept before the press.
        public float SecondsBefore = 8f;

        /// Seconds kept after the press.
        public float SecondsAfter = 2f;

        public float FramesPerSecond = 4f;

        /// Width in pixels of a kept frame; the height follows the screen's aspect.
        public int FrameWidth = 480;

        public int SheetColumns = 4;
        public int SheetMaxFrames = 20;

        /// The folder that receives one subfolder per moment. Empty uses a folder under the
        /// platform's persistent data path.
        public string OutputDirectory = string.Empty;

        /// Whether the capsule starts by itself when play begins, in the editor and development
        /// builds. Off, it runs only once a host calls `MomentCapsuleBehaviour.GetOrCreate`.
        public bool AutoStart = true;

        /// The key that saves a moment (`MomentHotkey`); empty binds none, for a host that
        /// calls `MomentRecorder.Request` from its own input.
        public string Hotkey = "F9";

        /// Whether the console messages of the window are kept as `log.csv`.
        public bool CaptureLog = true;

        /// Whether the duration of every rendered frame in the window is kept as `frametimes.csv`.
        public bool CaptureFrameTimes = true;

        /// Pulls every value into its usable range.
        public MomentSettings Clamp()
        {
            SecondsBefore = Mathf.Clamp(SecondsBefore, 0f, 120f);
            SecondsAfter = Mathf.Clamp(SecondsAfter, 0f, 60f);
            FramesPerSecond = Mathf.Clamp(FramesPerSecond, 0.5f, 30f);
            FrameWidth = Mathf.Clamp(FrameWidth, 64, 1920);
            SheetColumns = Mathf.Clamp(SheetColumns, 1, 8);
            SheetMaxFrames = Mathf.Clamp(SheetMaxFrames, 1, 64);
            OutputDirectory ??= string.Empty;
            Hotkey = Hotkey?.Trim() ?? string.Empty;
            return this;
        }

        /// How many frames the ring holds: the whole window plus a second of slack.
        public int FrameCapacity => Mathf.CeilToInt((SecondsBefore + SecondsAfter + 1f) * FramesPerSecond) + 2;

        /// How many frame durations the track holds: the whole window plus a second of slack at
        /// the fastest rate it is sized for.
        public int FrameTimeCapacity => Mathf.CeilToInt((SecondsBefore + SecondsAfter + 1f) * FrameTimeRate) + 2;

        /// The output folder, resolved against the persistent data path when none is set.
        public string ResolveOutputDirectory()
        {
            return string.IsNullOrEmpty(OutputDirectory)
                ? Path.Combine(Application.persistentDataPath, "Moments")
                : Path.GetFullPath(OutputDirectory);
        }

        /// The editor's settings file: `UserSettings/MomentCapsule.json` in the project.
        public static string SettingsPath =>
            Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), "UserSettings", FileName);

        /// The saved settings in the editor, else the defaults. Main thread only.
        public static MomentSettings Load()
        {
            MomentSettings settings = new();
#if UNITY_EDITOR
            try
            {
                string path = SettingsPath;
                if (File.Exists(path))
                {
                    JsonUtility.FromJsonOverwrite(File.ReadAllText(path), settings);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("Moment Capsule: settings file unreadable, using defaults. " + e.Message);
                settings = new MomentSettings();
            }
#endif
            return settings.Clamp();
        }

#if UNITY_EDITOR
        /// Writes the settings file. Main thread only.
        public void Save()
        {
            string path = SettingsPath;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, JsonUtility.ToJson(this, true));
        }
#endif
    }
}
