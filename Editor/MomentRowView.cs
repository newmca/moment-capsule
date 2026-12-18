using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace MomentCapsule.Panel
{
    /// One moment in the panel: its header, thumbnail and note, and, when opened, every kept
    /// frame with the stretch notes. A thin view; what it shows comes from `MomentLibrary`.
    internal sealed class MomentRowView : VisualElement
    {
        private const int ThumbnailWidth = 360;
        private const int FrameCellWidth = 168;

        private static readonly Color Selected = new(0.31f, 0.63f, 1f);
        private static readonly Color Active = new(1f, 0.62f, 0.2f);
        private static readonly Color Quiet = new(1f, 1f, 1f, 0.12f);

        private readonly MomentRow _row;
        private readonly Action _saved;
        private readonly List<Texture2D> _thumbnails = new();
        private readonly List<Texture2D> _frameTextures = new();
        private readonly List<MomentStretchNote> _draft;
        private readonly Label _waiting = new("waiting for a note");
        private readonly Label _status = new();
        private readonly VisualElement _body = new();
        private readonly Label _arrow = new();

        private List<MomentFrame> _frames;
        private readonly List<VisualElement> _cells = new();
        private VisualElement _framesBox;
        private VisualElement _stretchBox;
        private Button _addNote;
        private int _anchor = -1;
        private FrameRange _range;
        private MomentStretchNote _active;

        /// `saved` runs after a note of this moment is written.
        public MomentRowView(MomentRow row, bool open, Action saved)
        {
            _row = row;
            _saved = saved;
            _draft = new List<MomentStretchNote>(row.Manifest.notes);
            style.marginBottom = 8;
            style.paddingLeft = style.paddingRight = style.paddingTop = style.paddingBottom = 6;
            style.borderBottomWidth = style.borderTopWidth = style.borderLeftWidth = style.borderRightWidth = 1;
            SetBorder(this, Quiet);
            style.borderBottomLeftRadius = style.borderBottomRightRadius = 4;
            style.borderTopLeftRadius = style.borderTopRightRadius = 4;

            Add(BuildHeader());
            Add(_body);
            BuildBody();
            if (open)
            {
                SetOpen(true);
            }
            else
            {
                _arrow.text = ">";
                _framesBox.style.display = DisplayStyle.None;
            }
        }

        public string Id => _row.Id;

        /// Whether the kept frames are shown.
        public bool IsOpen => _framesBox.style.display != DisplayStyle.None;

        public void Dispose()
        {
            DestroyTextures(_frameTextures);
            DestroyTextures(_thumbnails);
        }

        private VisualElement BuildHeader()
        {
            VisualElement header = new();
            header.style.flexDirection = FlexDirection.Row;
            header.style.alignItems = Align.Center;
            header.style.marginBottom = 4;

            _arrow.style.width = 14;
            Label id = new(_row.Id);
            id.style.unityFontStyleAndWeight = FontStyle.Bold;
            id.style.marginRight = 12;
            Label time = new(_row.CreatedLocal.ToString("yyyy-MM-dd HH:mm:ss") + "   " + _row.WindowSeconds.ToString("0.0") + " s window");
            time.style.flexGrow = 1;
            _waiting.style.color = new Color(1f, 0.82f, 0.25f);
            _waiting.style.display = _row.IsWaiting ? DisplayStyle.Flex : DisplayStyle.None;

            header.Add(_arrow);
            header.Add(id);
            header.Add(time);
            header.Add(_waiting);
            header.RegisterCallback<PointerDownEvent>(_ => SetOpen(_framesBox.style.display == DisplayStyle.None));
            return header;
        }

        private void BuildBody()
        {
            VisualElement top = new();
            top.style.flexDirection = FlexDirection.Row;

            Texture2D thumbnail = LoadScaled(_row.SheetPath, ThumbnailWidth, _thumbnails);
            Image sheet = new() { image = thumbnail, scaleMode = ScaleMode.ScaleToFit };
            sheet.style.width = ThumbnailWidth;
            sheet.style.height = thumbnail != null ? ThumbnailWidth * (float)thumbnail.height / thumbnail.width : 80;
            sheet.style.marginRight = 8;
            sheet.style.flexShrink = 0;
            top.Add(sheet);

            VisualElement side = new();
            side.style.flexGrow = 1;
            side.style.flexShrink = 1;
            TextField note = new("Note on the whole moment") { multiline = true, value = _row.Manifest.note };
            note.style.minHeight = 64;
            note.style.whiteSpace = WhiteSpace.Normal;
            note.RegisterCallback<FocusOutEvent>(_ => Commit(() => MomentBundle.SetNote(_row.Directory, note.value)));
            side.Add(note);

            VisualElement buttons = new();
            buttons.style.flexDirection = FlexDirection.Row;
            buttons.style.marginTop = 4;
            buttons.Add(new Button(() => GUIUtility.systemCopyBuffer = _row.Directory) { text = "Copy path" });
            buttons.Add(new Button(() => GUIUtility.systemCopyBuffer = MomentLibrary.AgentPrompt(_row)) { text = "Copy for agent" });
            buttons.Add(new Button(() => EditorUtility.RevealInFinder(_row.Directory)) { text = "Reveal" });
            side.Add(buttons);
            side.Add(_status);
            top.Add(side);
            _body.Add(top);

            _framesBox = new VisualElement();
            _framesBox.style.marginTop = 6;
            _body.Add(_framesBox);
        }

        private void SetOpen(bool open)
        {
            _arrow.text = open ? "v" : ">";
            _framesBox.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (open && _frames == null)
            {
                BuildFrames();
            }
            else if (!open)
            {
                ReleaseFrames();
            }
        }

        private void BuildFrames()
        {
            _frames = MomentLibrary.Frames(_row);
            Label hint = new("Frames: click one, shift-click another to pick a stretch, then add a note to it.");
            hint.style.opacity = 0.7f;
            hint.style.marginBottom = 4;
            _framesBox.Add(hint);

            VisualElement grid = new();
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;
            for (int i = 0; i < _frames.Count; i++)
            {
                int index = i;
                MomentFrame frame = _frames[i];
                Texture2D texture = LoadScaled(frame.Path, 0, _frameTextures);
                VisualElement cell = new();
                cell.style.width = FrameCellWidth;
                cell.style.marginRight = 4;
                cell.style.marginBottom = 4;
                cell.style.borderBottomWidth = cell.style.borderTopWidth = cell.style.borderLeftWidth = cell.style.borderRightWidth = 3;
                SetBorder(cell, Color.clear);
                Image image = new() { image = texture, scaleMode = ScaleMode.ScaleToFit };
                image.style.width = FrameCellWidth - 6;
                image.style.height = texture != null ? (FrameCellWidth - 6) * (float)texture.height / texture.width : 90;
                cell.Add(image);
                cell.Add(new Label(frame.Label));
                cell.RegisterCallback<PointerDownEvent>(e => OnFrameClicked(index, e.shiftKey));
                _cells.Add(cell);
                grid.Add(cell);
            }

            _framesBox.Add(grid);
            _addNote = new Button(AddStretchNote) { text = "Add note to the selected stretch" };
            _addNote.SetEnabled(false);
            _addNote.style.alignSelf = Align.FlexStart;
            _framesBox.Add(_addNote);

            _stretchBox = new VisualElement();
            _stretchBox.style.marginTop = 4;
            _framesBox.Add(_stretchBox);
            RebuildStretchNotes();
        }

        private void ReleaseFrames()
        {
            _framesBox.Clear();
            _cells.Clear();
            _frames = null;
            _range = null;
            _active = null;
            _anchor = -1;
            DestroyTextures(_frameTextures);
        }

        private void OnFrameClicked(int index, bool shift)
        {
            if (!shift || _anchor < 0)
            {
                _anchor = index;
            }

            _range = MomentLibrary.Select(_frames, _anchor, index);
            _active = null;
            _addNote.SetEnabled(true);
            _addNote.text = "Add note to " + MomentLibrary.FrameLabel(_range.From) + " to " + MomentLibrary.FrameLabel(_range.To);
            RefreshHighlights();
        }

        private void AddStretchNote()
        {
            if (_range == null)
            {
                return;
            }

            MomentStretchNote note = MomentLibrary.NewStretch(_range);
            _draft.Add(note);
            _active = note;
            _range = null;
            _anchor = -1;
            _addNote.SetEnabled(false);
            _addNote.text = "Add note to the selected stretch";
            RebuildStretchNotes();
            RefreshHighlights();
        }

        private void RebuildStretchNotes()
        {
            _stretchBox.Clear();
            foreach (MomentStretchNote note in _draft)
            {
                MomentStretchNote captured = note;
                VisualElement line = new();
                line.style.flexDirection = FlexDirection.Row;
                line.style.alignItems = Align.FlexStart;
                line.style.marginBottom = 4;
                Label span = new(MomentLibrary.FrameLabel(note.from) + " to " + MomentLibrary.FrameLabel(note.to));
                span.style.width = 150;
                span.style.flexShrink = 0;
                TextField field = new() { multiline = true, value = note.text };
                field.style.flexGrow = 1;
                field.style.whiteSpace = WhiteSpace.Normal;
                field.RegisterCallback<FocusInEvent>(_ =>
                {
                    _active = captured;
                    RefreshHighlights();
                });
                field.RegisterCallback<FocusOutEvent>(_ =>
                {
                    captured.text = field.value;
                    Commit(() => MomentBundle.SetNotes(_row.Directory, _draft));
                });
                Button remove = new(() =>
                {
                    _draft.Remove(captured);
                    if (_active == captured)
                    {
                        _active = null;
                    }

                    Commit(() => MomentBundle.SetNotes(_row.Directory, _draft));
                    RebuildStretchNotes();
                    RefreshHighlights();
                })
                { text = "Remove" };
                line.Add(span);
                line.Add(field);
                line.Add(remove);
                _stretchBox.Add(line);
            }
        }

        private void RefreshHighlights()
        {
            for (int i = 0; i < _cells.Count; i++)
            {
                float time = _frames[i].Time;
                Color color = Color.clear;
                if (_active != null && MomentLibrary.Covers(_active, time))
                {
                    color = Active;
                }

                if (_range != null && i >= _range.First && i <= _range.Last)
                {
                    color = Selected;
                }

                SetBorder(_cells[i], color);
            }
        }

        private void Commit(Action write)
        {
            try
            {
                write();
                _row.Manifest = MomentBundle.Read(_row.Directory);
                _row.IsWaiting = MomentLibrary.IsWaiting(_row.Manifest);
                _waiting.style.display = _row.IsWaiting ? DisplayStyle.Flex : DisplayStyle.None;
                _status.text = string.Empty;
                _saved?.Invoke();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                _status.text = "Not saved: " + e.Message;
                _status.style.color = new Color(1f, 0.4f, 0.4f);
            }
        }

        /// Decodes an image file. A `width` above zero shrinks it to that width so a long list
        /// of sheets stays small in memory.
        private static Texture2D LoadScaled(string path, int width, List<Texture2D> owner)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                return null;
            }

            Texture2D full = new(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            if (!full.LoadImage(File.ReadAllBytes(path)))
            {
                UnityEngine.Object.DestroyImmediate(full);
                return null;
            }

            if (width <= 0 || full.width <= width)
            {
                owner.Add(full);
                return full;
            }

            Color32[] pixels = MomentLibrary.Downscale(full.GetPixels32(), full.width, full.height, width, out int height);
            Texture2D small = new(width, height, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            small.SetPixels32(pixels);
            small.Apply(false, true);
            UnityEngine.Object.DestroyImmediate(full);
            owner.Add(small);
            return small;
        }

        private static void DestroyTextures(List<Texture2D> textures)
        {
            foreach (Texture2D texture in textures)
            {
                if (texture != null)
                {
                    UnityEngine.Object.DestroyImmediate(texture);
                }
            }

            textures.Clear();
        }

        private static void SetBorder(VisualElement element, Color color)
        {
            element.style.borderBottomColor = element.style.borderTopColor = color;
            element.style.borderLeftColor = element.style.borderRightColor = color;
        }
    }
}
