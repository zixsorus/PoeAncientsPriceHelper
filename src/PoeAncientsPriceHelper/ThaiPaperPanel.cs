using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace PoeAncientsPriceHelper;

// The exchange list has dark right-aligned labels on strips of light parchment.
// Locate the paper first: a calibration may contain icons, text alone, or the
// scrollbar and game scenery. Keep y unchanged for the price overlay.
internal static class ThaiPaperPanel
{
    internal static Bitmap? Prepare(Bitmap frame, Action<string>? log = null, List<Rectangle>? labels = null)
    {
        int w = frame.Width, h = frame.Height;
        if (w < 64 || h < 16) return null;
        var pixels = new byte[w * h];
        var brightPixels = new int[h];
        var data = frame.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
        try
        {
            var line = new byte[w * 3];
            for (int y = 0; y < h; y++)
            {
                Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), line, 0, line.Length);
                for (int x = 0; x < w; x++)
                {
                    byte value = line[3*x+1];
                    pixels[y*w+x] = value;
                    if (value >= 130) brightPixels[y]++;
                }
            }
        }
        finally { frame.UnlockBits(data); }

        // Short lists leave most of the calibrated rectangle blank. Measure column
        // coverage only across light rows, or dark letters will split the page.
        // Require several strips for a sparse panel to reject isolated bright text.
        var light = new int[w];
        int paperHeight = 0, strips = 0, run = 0;
        for (int y = 0; y < h; y++)
        {
            if (brightPixels[y] * 3 < w) { run = 0; continue; }
            if (++run == 14) strips++;
            paperHeight++;
            for (int x = 0; x < w; x++)
                if (pixels[y*w+x] >= 130) light[x]++;
        }
        if (strips < 2 && paperHeight * 5 < h * 2) return null;

        // A vertical trough separates the right edge of the page from the scrollbar.
        int left = 0, right = 0, start = 0;
        for (int x = 0; x < w; x++)
        {
            if (light[x] * 5 < paperHeight * 2) start = x+1;
            else if (x+1-start > right-left) (left, right) = (start, x+1);
        }
        // A shaded one-pixel border can look like a missing suffix to TailUncertain.
        if (right > left && light[right-1] * 20 < paperHeight * 17) right--;
        int width = right-left;
        if (width < Math.Max(60, w/3)) return null;
        var result = new Bitmap(width, h, PixelFormat.Format24bppRgb);
        using (var graphics = Graphics.FromImage(result)) graphics.Clear(Color.White);

        // Ignore horizontal dividers and crop each row's icons at the whitespace
        // before its label, without discarding the stack marker on long rows.
        int top = 0;
        for (int y = 0; y <= h; y++)
        {
            int bright = 0;
            if (y < h)
                for (int x = left; x < right; x++)
                    if (pixels[y*w+x] >= 130) bright++;
            if (bright * 5 >= width) continue;
            int height = y-top;
            if (height >= 14)
            {
                int pad = Math.Clamp(height/9, 1, 6);
                int last = right;
                for (int x = right-1; x >= left; x--)
                {
                    bool ink = false;
                    for (int j = top+pad; j < y-pad; j++)
                        if (pixels[j*w+x] < 85) { ink = true; break; }
                    if (ink) last = x;
                    if (last-x > Math.Max(14, height/2)) break;
                }
                log?.Invoke($"Paper {left}..{right} strip {top}..{y} text {last}");
                int firstInk = y, finalInk = top, end = last;
                for (int j = top+pad; j < y-pad; j++)
                for (int x = Math.Max(left, last-3); x < right; x++)
                {
                    int v = Math.Clamp((pixels[j*w+x]-85)*3+130, 0, 255);
                    if (v < 130)
                    {
                        firstInk = Math.Min(firstInk, j);
                        finalInk = Math.Max(finalInk, j);
                        end = Math.Max(end, x);
                    }
                    if (v != 255) result.SetPixel(x-left,j,Color.FromArgb(v,v,v));
                }
                if (labels != null && finalInk - firstInk + 1 >= 5)
                {
                    // Two-line rewards have the icons above the label. Retain the
                    // text baseline instead of centering its price on the icons.
                    int glyphHeight = finalInk - firstInk + 1;
                    int labelTop = Math.Max(top + pad, firstInk - glyphHeight / 2);
                    var box = Rectangle.FromLTRB(Math.Max(0, last - left - 5), labelTop, width, y - pad);
                    labels.Add(last - left < 3 || right - end < 4 ? box with { Width = 0 } : box);
                }
            }
            top = y+1;
        }
        return result;
    }
}
