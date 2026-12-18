using System;
using System.Collections;
using UnityEngine;

namespace MomentCapsule
{
    /// The capsule's presence in a running scene: it owns the recorder, ticks it every frame
    /// and grabs the screen at the end of the frames that are due. Create it with `GetOrCreate`;
    /// it is hidden and survives scene loads. Leaving Play mode saves any press still waiting.
    [AddComponentMenu("")]
    [DisallowMultipleComponent]
    public sealed class MomentCapsuleBehaviour : MonoBehaviour
    {
        private static MomentCapsuleBehaviour _instance;

        private MomentRecorder _recorder;
        private FrameGrabber _grabber;
        private MomentHotkey _hotkey;
        private SampleTrack<LogSample> _log;
        private SampleTrack<FrameSample> _frameTimes;

        /// Raised once for each new behaviour, before its first frame: where a host sets its
        /// output folder, adds its tracks and takes over the hotkey. Subscribe before the first
        /// scene loads (`RuntimeInitializeLoadType.BeforeSceneLoad`); listeners are dropped when
        /// play begins.
        public static event Action<MomentCapsuleBehaviour> Created;

        /// Whether a behaviour is live.
        public static bool Exists => _instance != null;

        public MomentRecorder Recorder => _recorder;
        public MomentSettings Settings { get; private set; }

        /// The host's clock; scaled game time unless the host sets its own.
        public Func<double> Clock { get; set; } = () => Time.timeAsDouble;

        /// The live behaviour, or a new hidden one built with `settings` (the saved settings
        /// when null). The settings of an existing behaviour are not replaced.
        public static MomentCapsuleBehaviour GetOrCreate(MomentSettings settings = null)
        {
            if (_instance != null)
            {
                return _instance;
            }

            GameObject host = new("Moment Capsule")
            {
                hideFlags = HideFlags.HideInHierarchy | HideFlags.NotEditable,
            };
            host.SetActive(false);
            MomentCapsuleBehaviour behaviour = host.AddComponent<MomentCapsuleBehaviour>();
            behaviour.Initialize((settings ?? MomentSettings.Load()).Clamp());
            if (Application.isPlaying)
            {
                DontDestroyOnLoad(host);
            }

            _instance = behaviour;
            try
            {
                Created?.Invoke(behaviour);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }

            host.SetActive(true);
            return behaviour;
        }

        /// Saves any press still waiting and removes the live behaviour.
        public static void Shutdown()
        {
            if (_instance == null)
            {
                return;
            }

            MomentCapsuleBehaviour behaviour = _instance;
            _instance = null;
            behaviour.gameObject.SetActive(false);
            if (Application.isPlaying)
            {
                Destroy(behaviour.gameObject);
            }
            else
            {
                DestroyImmediate(behaviour.gameObject);
            }
        }

        /// Binds the key that saves a moment; an empty name binds none.
        public void SetHotkey(string name)
        {
            _hotkey = MomentHotkey.Parse(name);
            if (!_hotkey.IsValid)
            {
                Debug.LogWarning($"Moment Capsule: '{name}' is not a key name; no hotkey is bound.");
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
            Created = null;
        }

        private void Initialize(MomentSettings settings)
        {
            Settings = settings;
            _recorder = new MomentRecorder(settings);
            _grabber = new FrameGrabber(_recorder.Frames, settings);
            _recorder.Saved += WarnWhenNotSaved;
            SetHotkey(settings.Hotkey);
        }

        private static void WarnWhenNotSaved(MomentSaved saved)
        {
            if (!saved.Success)
            {
                Debug.LogWarning($"Moment Capsule: moment {saved.Id} not saved: {saved.Error}");
            }
        }

        private void OnEnable()
        {
            AddBuiltInTracks();
            if (_log != null)
            {
                Application.logMessageReceived += OnLogMessage;
            }

            StartCoroutine(GrabAtEndOfFrame());
        }

        private void OnDisable()
        {
            Application.logMessageReceived -= OnLogMessage;
            _recorder?.Flush();
        }

        /// Adds the log and frame-time tracks the settings ask for, after the host's own, once
        /// the host has had its say in `Created`.
        private void AddBuiltInTracks()
        {
            if (_log == null && Settings.CaptureLog)
            {
                _log = BuiltInTracks.Log();
                _recorder.AddTrack(_log);
            }

            if (_frameTimes == null && Settings.CaptureFrameTimes)
            {
                _frameTimes = BuiltInTracks.FrameTimes(Settings.FrameTimeCapacity);
                _recorder.AddTrack(_frameTimes);
            }
        }

        /// Only appends, and never logs, so a message the capsule itself writes is kept like any other.
        private void OnLogMessage(string message, string stack, LogType type)
        {
            double now = Clock();
            _log.Append(now, new LogSample { Time = now, Type = type, Message = message, Stack = stack });
        }

        private void OnDestroy()
        {
            _grabber?.Dispose();
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void Update()
        {
            double now = Clock();
            _frameTimes?.Append(now, new FrameSample { Time = now, DtMs = Time.unscaledDeltaTime * 1000f });
            if (_hotkey.WasPressedThisFrame())
            {
                _recorder.Request(now);
            }

            _recorder.Tick(now, Time.realtimeSinceStartupAsDouble);
        }

        private IEnumerator GrabAtEndOfFrame()
        {
            WaitForEndOfFrame endOfFrame = new();
            while (true)
            {
                yield return endOfFrame;
                double now = Clock();
                if (_grabber.Due(now))
                {
                    _grabber.Capture(now);
                }
            }
        }
    }
}
