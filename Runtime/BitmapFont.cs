namespace MomentCapsule
{
    /// A 5x7 bitmap font for the contact sheet's labels: the digits, `+`, `-`, `.` and `s`.
    /// Nothing is rasterised from a font asset, so a label reads the same on every platform
    /// and is drawn on a worker thread.
    internal static class BitmapFont
    {
        public const int GlyphWidth = 5;
        public const int GlyphHeight = 7;

        // Seven rows per glyph, top first; the low five bits of a row are its columns, the
        // leftmost column being bit 4.
        private static readonly byte[][] Digits =
        {
            new byte[] { 0b01110, 0b10001, 0b10011, 0b10101, 0b11001, 0b10001, 0b01110 },
            new byte[] { 0b00100, 0b01100, 0b00100, 0b00100, 0b00100, 0b00100, 0b01110 },
            new byte[] { 0b01110, 0b10001, 0b00001, 0b00010, 0b00100, 0b01000, 0b11111 },
            new byte[] { 0b11110, 0b00001, 0b00001, 0b01110, 0b00001, 0b00001, 0b11110 },
            new byte[] { 0b00010, 0b00110, 0b01010, 0b10010, 0b11111, 0b00010, 0b00010 },
            new byte[] { 0b11111, 0b10000, 0b11110, 0b00001, 0b00001, 0b10001, 0b01110 },
            new byte[] { 0b00110, 0b01000, 0b10000, 0b11110, 0b10001, 0b10001, 0b01110 },
            new byte[] { 0b11111, 0b00001, 0b00010, 0b00100, 0b01000, 0b01000, 0b01000 },
            new byte[] { 0b01110, 0b10001, 0b10001, 0b01110, 0b10001, 0b10001, 0b01110 },
            new byte[] { 0b01110, 0b10001, 0b10001, 0b01111, 0b00001, 0b00010, 0b01100 },
        };

        private static readonly byte[] Plus = { 0b00000, 0b00100, 0b00100, 0b11111, 0b00100, 0b00100, 0b00000 };
        private static readonly byte[] Minus = { 0b00000, 0b00000, 0b00000, 0b11111, 0b00000, 0b00000, 0b00000 };
        private static readonly byte[] Point = { 0b00000, 0b00000, 0b00000, 0b00000, 0b00000, 0b01100, 0b01100 };
        private static readonly byte[] Seconds = { 0b00000, 0b00000, 0b01111, 0b10000, 0b01110, 0b00001, 0b11110 };

        /// Whether the glyph has ink at `column` (0 is the left) of `row` (0 is the top).
        /// A character outside the font is blank.
        public static bool Bit(char glyph, int column, int row)
        {
            byte[] rows = Rows(glyph);
            return rows != null
                && column >= 0 && column < GlyphWidth
                && row >= 0 && row < GlyphHeight
                && (rows[row] >> (GlyphWidth - 1 - column) & 1) != 0;
        }

        private static byte[] Rows(char glyph)
        {
            if (glyph >= '0' && glyph <= '9')
            {
                return Digits[glyph - '0'];
            }

            return glyph switch
            {
                '+' => Plus,
                '-' => Minus,
                '.' => Point,
                's' => Seconds,
                _ => null,
            };
        }
    }
}
