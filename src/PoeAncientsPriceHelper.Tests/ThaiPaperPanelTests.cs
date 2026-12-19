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
