namespace MomentCapsule
{
    /// One screen frame copied out of the ring for a moment: RGB bytes, top row first.
    internal sealed class CapturedFrame
    {
        public double Time;
        public int Width;
        public int Height;
        public byte[] Rgb;
    }
}
