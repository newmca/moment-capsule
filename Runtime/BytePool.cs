using System.Collections.Generic;

namespace MomentCapsule
{
    /// Reusable byte arrays by length, shared between the main thread and the writers.
    internal sealed class BytePool
    {
        private readonly Dictionary<int, Stack<byte[]>> _free = new();

        public byte[] Rent(int length)
        {
            lock (_free)
            {
                if (_free.TryGetValue(length, out Stack<byte[]> stack) && stack.Count > 0)
                {
                    return stack.Pop();
                }
            }

            return new byte[length];
        }

        public void Return(byte[] array)
        {
            if (array == null)
            {
                return;
            }

            lock (_free)
            {
                if (!_free.TryGetValue(array.Length, out Stack<byte[]> stack))
                {
                    stack = new Stack<byte[]>();
                    _free[array.Length] = stack;
                }

                if (stack.Count < 64)
                {
                    stack.Push(array);
                }
            }
        }
    }
}
