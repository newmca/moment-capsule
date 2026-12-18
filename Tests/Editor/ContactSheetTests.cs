using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace MomentCapsule.Tests
{
    public sealed class ContactSheetTests
    {
        /// `count` frames of 480x300 from `first` in steps of `step`, each a flat grey the border
        /// and label colours cannot match.
        private static List<CapturedFrame> Frames(double first, double step, int count)
        {
            List<CapturedFrame> frames = new();
            for (int i = 0; i < count; i++)
            {
                byte[] rgb = new byte[480 * 300 * 3];
                for (int p = 0; p < rgb.Length; p++)
                {
                    rgb[p] = (byte)(90 + i % 5);
                }

                frames.Add(new CapturedFrame { Time = first + i * step, Width = 480, Height = 300, Rgb = rgb });
            }

            return frames;
        }

        private static byte[] PixelAt(byte[] sheet, SheetPlan plan, int x, int y)
        {
            int at = (y * plan.Width + x) * 3;
            return new[] { sheet[at], sheet[at + 1], sheet[at + 2] };
        }

        private static (int x, int y) CellOrigin(SheetPlan plan, int cell)
        {
            return (cell % plan.Columns * plan.CellWidth, cell / plan.Columns * plan.CellHeight);
        }

        [Test]
        public void Plan_KeepsAtMostTwentyCells_InFourColumns_UnderTheImageReadersLimit()
        {
            List<CapturedFrame> frames = Frames(-8.0, 0.25, 41);

            SheetPlan plan = ContactSheet.Plan(frames, 0.0, 4, 20);

            Assert.AreEqual(20, plan.Indices.Length);
            Assert.AreEqual(20, plan.Times.Length);
            Assert.AreEqual(4, plan.Columns);
            Assert.AreEqual(5, plan.Rows);
            Assert.AreEqual(384, plan.CellWidth);
            Assert.AreEqual(240, plan.CellHeight, "a 480x300 frame scales to a 384x240 cell");
            Assert.LessOrEqual(plan.Width, MomentSettings.SheetMaxSide);
            Assert.LessOrEqual(plan.Height, MomentSettings.SheetMaxSide);
            Assert.AreEqual(plan.Columns * plan.CellWidth, plan.Width);
            Assert.AreEqual(plan.Rows * plan.CellHeight, plan.Height);
            CollectionAssert.IsOrdered(plan.Times);
            Assert.AreEqual(-8f, plan.Times[0], 1e-4f, "the first frame is a cell");
            Assert.AreEqual(2f, plan.Times[plan.Times.Length - 1], 1e-4f, "the last frame is a cell");
            Assert.GreaterOrEqual(plan.Times[plan.PressCell], 0f, "the press cell is at or after the press");
            if (plan.PressCell > 0)
            {
                Assert.Less(plan.Times[plan.PressCell - 1], 0f, "and it is the first such cell");
            }

            Assert.AreEqual(0f, plan.Times[plan.PressCell], 1e-4f, "the frame at the press is always kept");
        }

        [Test]
        public void Plan_UsesEveryFrame_WhenThereAreFewerThanTheLimit_AndNarrowsTheSheet()
        {
            SheetPlan plan = ContactSheet.Plan(Frames(0.0, 0.25, 3), 0.0, 4, 20);

            Assert.AreEqual(3, plan.Indices.Length);
            Assert.AreEqual(3, plan.Columns);
            Assert.AreEqual(1, plan.Rows);
            Assert.AreEqual(0, plan.PressCell);
        }

        [Test]
        public void Plan_ShrinksTheCellsToFit_WhenOneColumnWouldRunPastTheLimit()
        {
            SheetPlan plan = ContactSheet.Plan(Frames(-4.0, 0.25, 20), 0.0, 1, 20);

            Assert.LessOrEqual(plan.Height, MomentSettings.SheetMaxSide);
            Assert.LessOrEqual(plan.Width, MomentSettings.SheetMaxSide);
            Assert.AreEqual(20, plan.Rows);
        }

        [Test]
        public void Render_BordersTheCellOfThePress_AndNoOther()
        {
            List<CapturedFrame> frames = Frames(-4.0, 0.25, 24);
            SheetPlan plan = ContactSheet.Plan(frames, 0.0, 4, 20);

            byte[] sheet = ContactSheet.Render(plan, frames);

            Assert.AreEqual(plan.Width * plan.Height * 3, sheet.Length);
            for (int cell = 0; cell < plan.Indices.Length; cell++)
            {
                (int x, int y) = CellOrigin(plan, cell);
                bool bordered = PixelAt(sheet, plan, x, y).SequenceEqual(ContactSheet.BorderColor);
                Assert.AreEqual(cell == plan.PressCell, bordered, "cell " + cell);
            }

            (int px, int py) = CellOrigin(plan, plan.PressCell);
            CollectionAssert.AreEqual(ContactSheet.BorderColor,
                PixelAt(sheet, plan, px + plan.CellWidth - 1, py + plan.CellHeight - 1), "the border runs round the whole cell");
        }

        [Test]
        public void Render_DrawsEachLabel_FromTheFontTable()
        {
            List<CapturedFrame> frames = Frames(-4.0, 0.25, 24);
            SheetPlan plan = ContactSheet.Plan(frames, 0.0, 4, 20);
            byte[] sheet = ContactSheet.Render(plan, frames);

            int advance = (BitmapFont.GlyphWidth + 1) * ContactSheet.LabelScale;
            foreach (int cell in new[] { 0, 3, plan.PressCell, plan.Indices.Length - 1 })
            {
                string label = ContactSheet.FormatLabel(plan.Times[cell]);
                (int x, int y) = CellOrigin(plan, cell);
                int originX = x + ContactSheet.LabelInset + ContactSheet.LabelPadding;
                int originY = y + ContactSheet.LabelInset + ContactSheet.LabelPadding;
                for (int glyph = 0; glyph < label.Length; glyph++)
                {
                    for (int row = 0; row < BitmapFont.GlyphHeight; row++)
                    {
                        for (int column = 0; column < BitmapFont.GlyphWidth; column++)
                        {
                            byte[] expected = BitmapFont.Bit(label[glyph], column, row)
                                ? ContactSheet.LabelColor
                                : ContactSheet.LabelBackdrop;
                            int left = originX + glyph * advance + column * ContactSheet.LabelScale;
                            int top = originY + row * ContactSheet.LabelScale;
                            string where = $"cell {cell} '{label}' glyph {glyph} bit {column},{row}";
                            CollectionAssert.AreEqual(expected, PixelAt(sheet, plan, left, top), where);
                            CollectionAssert.AreEqual(
                                expected,
                                PixelAt(sheet, plan, left + ContactSheet.LabelScale - 1, top + ContactSheet.LabelScale - 1),
                                where);
                        }
                    }
                }
            }
        }

        [Test]
        public void FormatLabel_WritesASignedTwoDecimalSecondsValue()
        {
            Assert.AreEqual("-7.75s", ContactSheet.FormatLabel(-7.75f));
            Assert.AreEqual("+0.00s", ContactSheet.FormatLabel(0f));
            Assert.AreEqual("+1.50s", ContactSheet.FormatLabel(1.5f));
            Assert.AreEqual("-10.00s", ContactSheet.FormatLabel(-10f));
        }

        [Test]
        public void TheFont_CoversTheLabelAlphabet_AndKnowsASampleGlyph()
        {
            foreach (char glyph in "0123456789+-.s")
            {
                bool any = false;
                for (int row = 0; row < BitmapFont.GlyphHeight; row++)
                {
                    for (int column = 0; column < BitmapFont.GlyphWidth; column++)
                    {
                        any |= BitmapFont.Bit(glyph, column, row);
                    }
                }

                Assert.IsTrue(any, "glyph '" + glyph + "' is blank");
            }

            Assert.IsTrue(BitmapFont.Bit('1', 2, 0), "the top of a one is its middle column");
            Assert.IsFalse(BitmapFont.Bit('1', 0, 0));
            Assert.IsFalse(BitmapFont.Bit('x', 2, 3), "an unknown glyph is blank");
        }
    }
}
