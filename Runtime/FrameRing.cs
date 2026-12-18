using System;
using System.Collections.Generic;

namespace MomentCapsule
{
    /// The last frames of the screen: a ring of slots whose RGB arrays are reused, so keeping a
    /// frame allocates nothing once the ring is full. Main thread only.
    internal sealed class FrameRing
    {
        internal sealed class Slot
        {
            public double Time;
            public int Width;
            public int Height;
            public byte[] Rgb;
            public bool Ready;

            /// Counts reuses of the slot, so a readback that finishes after the ring wrapped
            /// is told apart from the one the slot now holds.
            public int Generation;
        }

        private readonly Slot[] _slots;
        private readonly BytePool _pool;
        private int _next;
        private int _count;

        public FrameRing(int capacity, BytePool pool = null)
        {
            _slots = new Slot[Math.Max(1, capacity)];
            for (int i = 0; i < _slots.Length; i++)
            {
                _slots[i] = new Slot();
            }

            _pool = pool ?? new BytePool();
        }

        public BytePool Pool => _pool;
        public int Count => _count;

        /// Takes the oldest slot for a frame of `width` x `height` taken at `time`. It reads as
        /// empty until `Complete`.
        public Slot Begin(double time, int width, int height)
        {
            Slot slot = _slots[_next];
            _next = (_next + 1) % _slots.Length;
            if (_count < _slots.Length)
            {
                _count++;
            }

            int length = width * height * 3;
            if (slot.Rgb == null || slot.Rgb.Length != length)
            {
                _pool.Return(slot.Rgb);
                slot.Rgb = _pool.Rent(length);
            }

            slot.Time = time;
            slot.Width = width;
            slot.Height = height;
            slot.Ready = false;
            slot.Generation++;
            return slot;
        }

        /// Marks the slot's frame readable, unless the ring reused the slot since `generation`.
        public bool Complete(Slot slot, int generation)
        {
            if (slot.Generation != generation)
            {
                return false;
            }

            slot.Ready = true;
            return true;
        }

        /// Stores a frame whose RGB rows are already in `rgb`, top row first.
        public void Push(double time, int width, int height, byte[] rgb)
        {
            Slot slot = Begin(time, width, height);
            Buffer.BlockCopy(rgb, 0, slot.Rgb, 0, slot.Rgb.Length);
            slot.Ready = true;
        }

        /// Appends copies of the ready frames whose time lies in `[from, to]`, oldest first, and
        /// returns how many. The copies come from the pool; return them with `Release`.
        public int CopyWindow(double from, double to, List<CapturedFrame> into)
        {
            int added = 0;
            int oldest = (_next - _count + _slots.Length) % _slots.Length;
            for (int i = 0; i < _count; i++)
            {
                Slot slot = _slots[(oldest + i) % _slots.Length];
                if (!slot.Ready || slot.Time < from || slot.Time > to)
                {
                    continue;
                }

                byte[] copy = _pool.Rent(slot.Rgb.Length);
                Buffer.BlockCopy(slot.Rgb, 0, copy, 0, copy.Length);
                into.Add(new CapturedFrame { Time = slot.Time, Width = slot.Width, Height = slot.Height, Rgb = copy });
                added++;
            }

            return added;
        }

        public void Release(List<CapturedFrame> frames)
        {
            foreach (CapturedFrame frame in frames)
            {
                _pool.Return(frame.Rgb);
                frame.Rgb = null;
            }

            frames.Clear();
        }
    }
}
