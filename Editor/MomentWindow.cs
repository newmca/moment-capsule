using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace MomentCapsule.Panel
{
    /// `Window > Moment Capsule`: every saved moment, newest first, with its notes. The
    /// listing, ordering and counts come from `MomentLibrary`; this is the view.
    public sealed class MomentWindow : EditorWindow
    {
        private const int PageSize = 20;

        private readonly List<MomentRowView> _rows = new();
        private ScrollView _list;
        private Label _summary;
        private int _shown = PageSize;
        private bool _openNewest;
        private string _signature;

        [MenuItem("Window/Moment Capsule")]
        public static void Open()
        {
            GetWindow<MomentWindow>("Moment Capsule").Show();
        }

        /// Shows the panel, or focuses it, scrolled to the newest moment.
        public static void OpenOrFocus()
        {
            MomentWindow window = GetWindow<MomentWindow>("Moment Capsule");
            window.Show();
            window.Focus();
            window._openNewest = true;
            window._shown = PageSize;
            window.Refresh();
            if (window._list != null)
            {
                window._list.scrollOffset = Vector2.zero;
            }
        }

        public void CreateGUI()
        {
            VisualElement root = rootVisualElement;
            root.style.paddingLeft = root.style.paddingRight = 8;
            root.style.paddingTop = 6;

            VisualElement bar = new();
            bar.style.flexDirection = FlexDirection.Row;
            bar.style.alignItems = Align.Center;
            _summary = new Label();
            _summary.style.flexGrow = 1;
            bar.Add(_summary);
            bar.Add(new Button(Refresh) { text = "Refresh" });
            root.Add(bar);
            root.Add(BuildSettings());

            _list = new ScrollView(ScrollViewMode.Vertical);
            _list.style.flexGrow = 1;
            root.Add(_list);
            Refresh();
        }

        /// Coming back to the panel rebuilds the list only when the folder changed, so an open
        /// moment and its selected frames survive a trip to another window.
        private void OnFocus()
        {
            if (_list != null && MomentPaths.Library().Signature() != _signature)
            {
                Refresh();
            }
        }

        private void OnDestroy()
        {
            DisposeRows();
        }

        private void Refresh()
        {
            HashSet<string> open = new();
            foreach (MomentRowView row in _rows)
            {
                if (row.IsOpen)
                {
                    open.Add(row.Id);
                }
            }

            DisposeRows();
            _list.Clear();

            MomentLibrary library = MomentPaths.Library();
            _signature = library.Signature();
            List<MomentRow> rows = library.Rows();
            int waiting = rows.FindAll(row => row.IsWaiting).Count;
            _summary.text = rows.Count + " moments, " + waiting + " waiting for a note   " + library.OutputDirectory;
            int session = MomentSession.LastSessionMoments;
            if (session > 0)
            {
                _summary.text = session + " saved in the last session.   " + _summary.text;
            }

            if (rows.Count == 0)
            {
                _list.Add(new Label("No moments yet. Press the hotkey (F9 unless changed), or your game's own key, during Play mode."));
            }

            for (int i = 0; i < rows.Count && i < _shown; i++)
            {
                MomentRowView view = new(
                    rows[i],
                    (_openNewest && i == 0) || open.Contains(rows[i].Id),
                    () => _signature = MomentPaths.Library().Signature());
                _rows.Add(view);
                _list.Add(view);
            }

            if (rows.Count > _shown)
            {
                _list.Add(new Button(() =>
                {
                    _shown += PageSize;
                    Refresh();
                })
                { text = "Show older (" + (rows.Count - _shown) + " more)" });
            }

            _openNewest = false;
        }

        private VisualElement BuildSettings()
        {
            Foldout foldout = new() { text = "Settings", value = false };
            MomentSettings settings = MomentSettings.Load();

            void Save()
            {
                settings.Clamp().Save();
            }

            FloatField before = new("Seconds before") { value = settings.SecondsBefore };
            before.RegisterValueChangedCallback(e => { settings.SecondsBefore = e.newValue; Save(); });
            FloatField after = new("Seconds after") { value = settings.SecondsAfter };
            after.RegisterValueChangedCallback(e => { settings.SecondsAfter = e.newValue; Save(); });
            FloatField fps = new("Frames per second") { value = settings.FramesPerSecond };
            fps.RegisterValueChangedCallback(e => { settings.FramesPerSecond = e.newValue; Save(); });
            IntegerField width = new("Frame width") { value = settings.FrameWidth };
            width.RegisterValueChangedCallback(e => { settings.FrameWidth = e.newValue; Save(); });
            TextField folder = new("Output folder") { value = settings.OutputDirectory, isDelayed = true };
            folder.tooltip = "A running host sets its own folder; the panel follows it after Play mode.";
            folder.RegisterValueChangedCallback(e =>
            {
                settings.OutputDirectory = e.newValue;
                Save();
                Refresh();
            });
            Toggle autoStart = new("Start by itself when Play begins") { value = settings.AutoStart };
            autoStart.tooltip = "Off, the capsule runs only when the game's own code starts it.";
            autoStart.RegisterValueChangedCallback(e => { settings.AutoStart = e.newValue; Save(); });
            TextField hotkey = new("Hotkey") { value = settings.Hotkey, isDelayed = true };
            hotkey.tooltip = "A key name such as F9 or M; empty binds none. A game that binds its own key overrides this.";
            hotkey.RegisterValueChangedCallback(e =>
            {
                settings.Hotkey = e.newValue;
                Save();
                hotkey.SetValueWithoutNotify(settings.Hotkey);
                hotkey.style.color = MomentHotkey.Parse(settings.Hotkey).IsValid
                    ? new StyleColor(StyleKeyword.Null)
                    : new StyleColor(new Color(0.9f, 0.4f, 0.3f));
            });
            Toggle keepLog = new("Keep the console log") { value = settings.CaptureLog };
            keepLog.tooltip = "Saves the console messages of the window as log.csv.";
            keepLog.RegisterValueChangedCallback(e => { settings.CaptureLog = e.newValue; Save(); });
            Toggle keepFrameTimes = new("Keep frame times") { value = settings.CaptureFrameTimes };
            keepFrameTimes.tooltip = "Saves the duration of every rendered frame in the window as frametimes.csv.";
            keepFrameTimes.RegisterValueChangedCallback(e => { settings.CaptureFrameTimes = e.newValue; Save(); });
            Toggle notify = new("Show a notification on the Game view at the press") { value = MomentSession.NotifyOnPress };
            notify.RegisterValueChangedCallback(e => MomentSession.NotifyOnPress = e.newValue);
            Toggle open = new("Open this panel after Play mode saved a moment") { value = MomentSession.OpenOnExit };
            open.RegisterValueChangedCallback(e => MomentSession.OpenOnExit = e.newValue);
            Label hint = new("Takes effect the next time Play mode starts.");
            hint.style.opacity = 0.7f;

            foldout.Add(before);
            foldout.Add(after);
            foldout.Add(fps);
            foldout.Add(width);
            foldout.Add(folder);
            foldout.Add(autoStart);
            foldout.Add(hotkey);
            foldout.Add(keepLog);
            foldout.Add(keepFrameTimes);
            foldout.Add(notify);
            foldout.Add(open);
            foldout.Add(hint);
            return foldout;
        }

        private void DisposeRows()
        {
            foreach (MomentRowView row in _rows)
            {
                row.Dispose();
            }

            _rows.Clear();
        }
    }
}
