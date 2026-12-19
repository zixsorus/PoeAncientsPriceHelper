using System.Drawing;
using System.Drawing.Imaging;

namespace PoeAncientsPriceHelper.Tests;

public class ThaiPaperPanelTests
{
    [Theory]
    [InlineData(PixelFormat.Format24bppRgb)]
    [InlineData(PixelFormat.Format32bppRgb)]
    public void PreservesLongLabelAndYWithoutIconsDividersOrGutter(PixelFormat format)
    {
        using var frame = new Bitmap(416, 188, format);
        using (var g = Graphics.FromImage(frame))
        using (var paper = new SolidBrush(Color.FromArgb(165, 160, 155)))
        {
            g.Clear(Color.Black);
            for (int y = 0; y < frame.Height; y += 47)
            {
                g.FillRectangle(paper, 0, y + 3, 315, 40);
                g.FillRectangle(Brushes.Black, 8, y + 14, 20, 12);
                g.FillRectangle(Brushes.Black, 65, y + 16, 9, 10);
                for (int x = 84; x < 305; x += 10)
                    g.FillRectangle(Brushes.Black, x, y + 16, 5, 10);
            }
        }
        var detector = new ListDetector();
        Assert.True(detector.SampleAverage(frame).G <= 100);
        Assert.True(detector.SampleAverage(frame, thai: true).G > 100);
        using var cleaned = ThaiPaperPanel.Prepare(frame);
        Assert.NotNull(cleaned);
        Assert.Equal(new Size(315, 188), cleaned.Size);
        for (int y = 0; y < frame.Height; y += 47)
        {
            Assert.Equal(255, cleaned.GetPixel(12, y + 20).G);
            Assert.Equal(0, cleaned.GetPixel(65, y + 20).G);
            Assert.Equal(0, cleaned.GetPixel(304, y + 20).G);
            Assert.Equal(255, cleaned.GetPixel(304, y + 46).G);
        }
    }

    [Theory]
    [InlineData(3)]
    [InlineData(6)]
    [InlineData(7)]
    public void ShortListsKeepTheWholeLabelAboveUnusedPaper(int rows)
    {
        using var frame = new Bitmap(460, 528);
        using (var g = Graphics.FromImage(frame))
        {
            g.Clear(Color.FromArgb(100, 92, 78));
            for (int i = 0; i < rows; i++)
            {
                g.FillRectangle(Brushes.Wheat, 0, 16 + 47*i, 405, 39);
                // Partly shaded border beyond the right margin.
                g.FillRectangle(Brushes.Wheat, 405, 16 + 47*i, 1, 31);
                for (int x = 255; x < 397; x += 10)
                    g.FillRectangle(Brushes.Black, x, 25 + 47*i, 5, 16);
            }
        }
        using var cleaned = ThaiPaperPanel.Prepare(frame);
        Assert.NotNull(cleaned);
        Assert.Equal(405, cleaned.Width);
        for (int i = 0; i < rows; i++)
            Assert.Equal(0, cleaned.GetPixel(396, 32 + 47*i).G);
    }

    [Fact]
    public void LeavesDarkPanelsToTheInvertedScanner()
    {
        using var frame = new Bitmap(320, 100);
        using (var g = Graphics.FromImage(frame))
        {
            g.Clear(Color.Black);
            g.FillRectangle(Brushes.White, 100, 38, 200, 18);
        }
        using var result = ThaiPaperPanel.Prepare(frame);
        Assert.Null(result);
    }
}
