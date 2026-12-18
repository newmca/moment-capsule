using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace MomentCapsule
{
    /// Takes the screen into the frame ring at a fixed rate: copy it into a render texture, scale
    /// it to the frame width on the GPU, and read it back asynchronously into a ring slot, so the
    /// main thread never waits on the GPU. A frame costs one blit, one request and one row copy;
    /// between frames the grabber does nothing. Main thread only.
    internal sealed class FrameGrabber : IDisposable
    {
        private readonly FrameRing _ring;
        private readonly int _frameWidth;
        private readonly double _interval;
        private readonly Action<AsyncGPUReadbackRequest, FrameRing.Slot, int> _onReadback;
        private RenderTexture _screen;
        private RenderTexture _scaled;
        private byte[] _scratch;
        private double _next = double.NegativeInfinity;
        private bool _disposed;

        public FrameGrabber(FrameRing ring, MomentSettings settings)
        {
            _ring = ring;
            _frameWidth = settings.FrameWidth;
            _interval = 1.0 / settings.FramesPerSecond;
            _onReadback = Receive;
        }

        /// Whether a frame is due at `now` on the host's clock.
        public bool Due(double now)
        {
            return !_disposed && now >= _next;
        }

        /// Grabs the screen. Call once the frame has finished rendering (end of frame).
        public void Capture(double now)
        {
            _next = double.IsNegativeInfinity(_next) ? now + _interval : Math.Max(_next + _interval, now);
            if (!CanGrab())
            {
                return;
            }

            int width = _frameWidth;
            int height = Mathf.Max(1, Mathf.RoundToInt(width * (float)Screen.height / Screen.width));
            EnsureTextures(width, height);
            ScreenCapture.CaptureScreenshotIntoRenderTexture(_screen);
            Graphics.Blit(_screen, _scaled);

            FrameRing.Slot slot = _ring.Begin(now, width, height);
            int generation = slot.Generation;
            AsyncGPUReadback.Request(_scaled, 0, TextureFormat.RGBA32, request => _onReadback(request, slot, generation));
        }

        public void Dispose()
        {
            _disposed = true;
            Release(ref _screen);
            Release(ref _scaled);
        }

        private static bool CanGrab()
        {
            return Application.isPlaying
                && !Application.isBatchMode
                && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null
                && SystemInfo.supportsAsyncGPUReadback
                && Screen.width > 0
                && Screen.height > 0;
        }

        private void EnsureTextures(int width, int height)
        {
            if (_screen == null || _screen.width != Screen.width || _screen.height != Screen.height)
            {
                Release(ref _screen);
                _screen = new RenderTexture(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32)
                {
                    name = "Moment Capsule screen",
                    hideFlags = HideFlags.HideAndDontSave,
                };
            }

            if (_scaled == null || _scaled.width != width || _scaled.height != height)
            {
                Release(ref _scaled);
                _scaled = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
                {
                    name = "Moment Capsule scaled",
                    filterMode = FilterMode.Bilinear,
                    hideFlags = HideFlags.HideAndDontSave,
                };
            }
        }

        private static void Release(ref RenderTexture texture)
        {
            if (texture != null)
            {
                texture.Release();
                UnityEngine.Object.Destroy(texture);
            }

            texture = null;
        }

        /// Converts the readback's RGBA rows to the slot's RGB rows, top row first.
        private void Receive(AsyncGPUReadbackRequest request, FrameRing.Slot slot, int generation)
        {
            if (_disposed || request.hasError || slot.Generation != generation)
            {
                return;
            }

            int width = slot.Width;
            int height = slot.Height;
            var data = request.GetData<byte>();
            if (data.Length < width * height * 4)
            {
                return;
            }

            if (_scratch == null || _scratch.Length != data.Length)
            {
                _scratch = new byte[data.Length];
            }

            data.CopyTo(_scratch);
            byte[] rgb = slot.Rgb;
            for (int y = 0; y < height; y++)
            {
                int source = (FlipRows ? height - 1 - y : y) * width * 4;
                int target = y * width * 3;
                for (int x = 0; x < width; x++)
                {
                    rgb[target++] = _scratch[source];
                    rgb[target++] = _scratch[source + 1];
                    rgb[target++] = _scratch[source + 2];
                    source += 4;
                }
            }

            _ring.Complete(slot, generation);
        }

        /// Whether the readback's first row is the bottom of the picture.
        private static bool FlipRows => !SystemInfo.graphicsUVStartsAtTop;
    }
}
