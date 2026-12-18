using System;
using System.Collections.Generic;
using System.Globalization;

namespace MomentCapsule
{
    /// Which frames a contact sheet shows and where: pure arithmetic, so it runs on the main
    /// thread and its numbers go into the moment's index before the worker draws anything.
    internal sealed class SheetPlan
    {
        /// Indices into the frame list, oldest first.
        public int[] Indices;

        /// Each cell's seconds from the press.
        public float[] Times;

        public int Columns;
        public int Rows;
        public int CellWidth;
        public int CellHeight;
        public int Width;
        public int Height;

        /// The cell holding the press, or the first one after it.
        public int PressCell;
    }

    /// Lays frames out as a labelled grid in one RGB image, top row first.
    internal static class ContactSheet
    {
        public const int PreferredCellWidth = 384;
        public const int BorderWidth = 3;

        /// Distance from a cell's corner to its label's backdrop, in pixels.
        public const int LabelInset = 6;

        /// Backdrop margin around the label's text, in pixels.
        public const int LabelPadding = 2;

        /// Pixels per font pixel.
        public const int LabelScale = 2;

        public static readonly byte[] BorderColor = { 255, 64, 0 };
        public static readonly byte[] LabelColor = { 255, 255, 255 };
        public static readonly byte[] LabelBackdrop = { 0, 0, 0 };

        private const byte Ground = 24;

        /// Chooses up to `maxFrames` of `frames` (oldest first), spread evenly and always
        /// including the first, the last and the press cell. Null when there are no frames.
        public static SheetPlan Plan(IReadOnlyList<CapturedFrame> frames, double press, int columns, int maxFrames)
        {
            int count = frames.Count;
            if (count == 0)
            {
                return null;
            }

            int pressIndex = count - 1;
            for (int i = 0; i < count; i++)
            {
                if (frames[i].Time >= press)
                {
                    pressIndex = i;
                    break;
                }
            }

            maxFrames = Math.Max(1, maxFrames);
            int[] indices;
            if (count <= maxFrames)
            {
                indices = new int[count];
                for (int i = 0; i < count; i++)
                {
                    indices[i] = i;
                }
            }
            else
            {
                indices = new int[maxFrames];
                for (int i = 0; i < maxFrames; i++)
                {
                    indices[i] = maxFrames == 1 ? pressIndex : (int)Math.Round(i * (count - 1) / (double)(maxFrames - 1));
                }

                if (Array.IndexOf(indices, pressIndex) < 0)
                {
                    int nearest = 1;
                    for (int i = 1; i < maxFrames - 1; i++)
                    {
                        if (Math.Abs(indices[i] - pressIndex) < Math.Abs(indices[nearest] - pressIndex))
                        {
                            nearest = i;
                        }
                    }

                    indices[maxFrames == 1 ? 0 : maxFrames == 2 ? 1 : nearest] = pressIndex;
                    Array.Sort(indices);
                }
            }

            columns = Math.Max(1, Math.Min(columns, indices.Length));
            int rows = (indices.Length + columns - 1) / columns;
            CapturedFrame lead = frames[indices[0]];
            double aspect = lead.Height / (double)Math.Max(1, lead.Width);
            int cellWidth = Math.Min(PreferredCellWidth, MomentSettings.SheetMaxSide / columns);
            int cellHeight = Math.Max(1, (int)Math.Round(cellWidth * aspect));
            if (rows * cellHeight > MomentSettings.SheetMaxSide)
            {
                cellHeight = MomentSettings.SheetMaxSide / rows;
                cellWidth = Math.Max(1, (int)Math.Round(cellHeight / aspect));
            }

            float[] times = new float[indices.Length];
            int pressCell = 0;
            for (int i = 0; i < indices.Length; i++)
            {
                times[i] = (float)(frames[indices[i]].Time - press);
                if (indices[i] == pressIndex)
                {
                    pressCell = i;
                }
            }

            return new SheetPlan
            {
                Indices = indices,
                Times = times,
                Columns = columns,
                Rows = rows,
                CellWidth = cellWidth,
                CellHeight = cellHeight,
                Width = columns * cellWidth,
                Height = rows * cellHeight,
                PressCell = pressCell,
            };
        }

        /// Draws the plan's cells into one RGB buffer, top row first. Touches no Unity object.
        public static byte[] Render(SheetPlan plan, IReadOnlyList<CapturedFrame> frames)
        {
            byte[] sheet = new byte[plan.Width * plan.Height * 3];
            Array.Fill(sheet, Ground);
            for (int cell = 0; cell < plan.Indices.Length; cell++)
            {
                int left = cell % plan.Columns * plan.CellWidth;
                int top = cell / plan.Columns * plan.CellHeight;
                DrawFrame(sheet, plan, left, top, frames[plan.Indices[cell]]);
                if (cell == plan.PressCell)
                {
                    DrawBorder(sheet, plan, left, top);
                }

                DrawLabel(sheet, plan, left + LabelInset, top + LabelInset, FormatLabel(plan.Times[cell]));
            }

            return sheet;
        }

        /// A signed two-decimal seconds value: `-7.75s`, `+0.00s`.
        public static string FormatLabel(float seconds)
        {
            double rounded = Math.Round(seconds, 2, MidpointRounding.AwayFromZero);
            return (rounded < 0 ? "-" : "+") + Math.Abs(rounded).ToString("F2", CultureInfo.InvariantCulture) + "s";
        }

        /// Scales a frame into the cell with bilinear sampling.
        private static void DrawFrame(byte[] sheet, SheetPlan plan, int left, int top, CapturedFrame frame)
        {
            double scaleX = frame.Width / (double)plan.CellWidth;
            double scaleY = frame.Height / (double)plan.CellHeight;
            for (int y = 0; y < plan.CellHeight; y++)
            {
                double sourceY = Math.Min(frame.Height - 1, Math.Max(0, (y + 0.5) * scaleY - 0.5));
                int y0 = (int)sourceY;
                int y1 = Math.Min(frame.Height - 1, y0 + 1);
                double fy = sourceY - y0;
                int target = ((top + y) * plan.Width + left) * 3;
                for (int x = 0; x < plan.CellWidth; x++)
                {
                    double sourceX = Math.Min(frame.Width - 1, Math.Max(0, (x + 0.5) * scaleX - 0.5));
                    int x0 = (int)sourceX;
                    int x1 = Math.Min(frame.Width - 1, x0 + 1);
                    double fx = sourceX - x0;
                    for (int c = 0; c < 3; c++)
                    {
                        double a = frame.Rgb[(y0 * frame.Width + x0) * 3 + c] * (1 - fx) + frame.Rgb[(y0 * frame.Width + x1) * 3 + c] * fx;
                        double b = frame.Rgb[(y1 * frame.Width + x0) * 3 + c] * (1 - fx) + frame.Rgb[(y1 * frame.Width + x1) * 3 + c] * fx;
                        sheet[target + x * 3 + c] = (byte)Math.Round(a * (1 - fy) + b * fy);
                    }
                }
            }
        }

        private static void DrawBorder(byte[] sheet, SheetPlan plan, int left, int top)
        {
            for (int y = 0; y < plan.CellHeight; y++)
            {
                for (int x = 0; x < plan.CellWidth; x++)
                {
                    bool edge = x < BorderWidth || y < BorderWidth
                        || x >= plan.CellWidth - BorderWidth || y >= plan.CellHeight - BorderWidth;
                    if (edge)
                    {
                        Fill(sheet, plan.Width, left + x, top + y, 1, 1, BorderColor);
                    }
                }
            }
        }

        private static void DrawLabel(byte[] sheet, SheetPlan plan, int left, int top, string text)
        {
            int advance = (BitmapFont.GlyphWidth + 1) * LabelScale;
            int textWidth = text.Length * advance - LabelScale;
            int textHeight = BitmapFont.GlyphHeight * LabelScale;
            Fill(
                sheet, plan.Width, left, top,
                textWidth + 2 * LabelPadding, textHeight + 2 * LabelPadding, LabelBackdrop);
            for (int glyph = 0; glyph < text.Length; glyph++)
            {
                for (int row = 0; row < BitmapFont.GlyphHeight; row++)
                {
                    for (int column = 0; column < BitmapFont.GlyphWidth; column++)
                    {
                        if (BitmapFont.Bit(text[glyph], column, row))
                        {
                            Fill(
                                sheet, plan.Width,
                                left + LabelPadding + glyph * advance + column * LabelScale,
                                top + LabelPadding + row * LabelScale,
                                LabelScale, LabelScale, LabelColor);
                        }
                    }
                }
            }
        }

        private static void Fill(byte[] sheet, int sheetWidth, int left, int top, int width, int height, byte[] color)
        {
            int rows = sheet.Length / 3 / sheetWidth;
            for (int y = top; y < top + height && y < rows; y++)
            {
                for (int x = left; x < left + width && x < sheetWidth; x++)
                {
                    int at = (y * sheetWidth + x) * 3;
                    sheet[at] = color[0];
                    sheet[at + 1] = color[1];
                    sheet[at + 2] = color[2];
                }
            }
        }
    }
}
