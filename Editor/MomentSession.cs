using System;
using System.Globalization;
using UnityEditor;
using UnityEngine;

namespace MomentCapsule.Panel
{
    /// Follows each Play mode session: remembers where the host writes moments, counts the
    /// ones saved during the session, and brings the panel up when leaving Play mode.
    [InitializeOnLoad]
    public static class MomentSession
    {
        public const string OpenOnExitKey = "MomentCapsule.OpenPanelAfterPlay";
        public const string NotifyOnPressKey = "MomentCapsule.NotifyOnPress";

        private const string StartKey = "MomentCapsule.SessionStartUtc";
        private const string CountKey = "MomentCapsule.SessionMoments";
        private const string OpenPendingKey = "MomentCapsule.OpenPanelPending";

        static MomentSession()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            EditorApplication.update += OpenPendingPanel;
            MomentRecorder.AnyRequested += OnRequested;
            MomentRecorder.AnySaved += OnSaved;
        }

        /// Whether a press shows a notification on the Game view. The editor draws it over the
        /// window, so it is not part of the game's picture and never lands in a kept frame.
        public static bool NotifyOnPress
        {
            get => EditorPrefs.GetBool(NotifyOnPressKey, true);
            set => EditorPrefs.SetBool(NotifyOnPressKey, value);
        }

        public static bool OpenOnExit
        {
            get => EditorPrefs.GetBool(OpenOnExitKey, true);
            set => EditorPrefs.SetBool(OpenOnExitKey, value);
        }

        /// How many moments the last Play mode session saved.
        public static int LastSessionMoments => SessionState.GetInt(CountKey, 0);

        private static void OnRequested(string id)
        {
            if (NotifyOnPress)
            {
                ShowOnPlayViews("Moment marked");
            }
        }

        private static void OnSaved(MomentSaved saved)
        {
            if (!saved.Success && NotifyOnPress)
            {
                ShowOnPlayViews("Moment not saved: " + saved.Error);
            }
        }

        /// Shows `text` on every open play view (the Game view, the Device Simulator).
        private static void ShowOnPlayViews(string text)
        {
            Type playView = typeof(EditorWindow).Assembly.GetType("UnityEditor.PlayModeView");
            foreach (EditorWindow window in Resources.FindObjectsOfTypeAll<EditorWindow>())
            {
                bool isPlayView = playView != null
                    ? playView.IsInstanceOfType(window)
                    : window.GetType().Name == "GameView";
                if (isPlayView)
                {
                    window.ShowNotification(new GUIContent(text), 1.0);
                    window.Repaint();
                }
            }
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange change)
        {
            switch (change)
            {
                case PlayModeStateChange.EnteredPlayMode:
                    SessionState.SetString(StartKey, DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture));
                    SessionState.SetInt(CountKey, 0);
                    break;
                case PlayModeStateChange.ExitingPlayMode:
                    AdoptHostOutputDirectory();
                    break;
                case PlayModeStateChange.EnteredEditMode:
                    CloseSession();
                    break;
            }
        }

        /// The running host decides where moments go; the panel follows it afterwards.
        private static void AdoptHostOutputDirectory()
        {
            MomentCapsuleBehaviour[] live = UnityEngine.Object.FindObjectsByType<MomentCapsuleBehaviour>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (live.Length == 0)
            {
                return;
            }

            string directory = live[0].Settings.ResolveOutputDirectory();
            MomentSettings saved = MomentSettings.Load();
            if (saved.OutputDirectory == directory)
            {
                return;
            }

            saved.OutputDirectory = directory;
            saved.Save();
        }

        private static void CloseSession()
        {
            string start = SessionState.GetString(StartKey, string.Empty);
            if (start.Length == 0 || !DateTime.TryParse(
                    start, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime startedUtc))
            {
                return;
            }

            SessionState.EraseString(StartKey);
            int count = MomentPaths.Library().CountSince(startedUtc);
            SessionState.SetInt(CountKey, count);
            if (MomentLibrary.ShouldOpenPanel(count, OpenOnExit))
            {
                SessionState.SetBool(OpenPendingKey, true);
            }
        }

        /// Opens the panel once the editor is back in Edit mode and idle. The request is a
        /// session flag polled here, so a script reload or another tool's failing callback
        /// between leaving Play mode and the next editor tick cannot lose it.
        private static void OpenPendingPanel()
        {
            if (!SessionState.GetBool(OpenPendingKey, false)
                || EditorApplication.isPlayingOrWillChangePlaymode
                || EditorApplication.isCompiling
                || EditorApplication.isUpdating)
            {
                return;
            }

            SessionState.SetBool(OpenPendingKey, false);
            MomentWindow.OpenOrFocus();
        }
    }
}
