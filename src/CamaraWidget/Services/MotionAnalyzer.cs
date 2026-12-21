using System.Drawing;
using CamaraWidget.Models;

namespace CamaraWidget.Services;

public sealed class MotionAnalyzer
{
    private byte[]? _previous;

    public bool Analyze(string file, CameraConfig camera)
    {
        using var source = new Bitmap(file);
        int x0 = Math.Clamp((int)(source.Width * camera.MotionZoneX), 0, source.Width - 1);
        int y0 = Math.Clamp((int)(source.Height * camera.MotionZoneY), 0, source.Height - 1);
        int x1 = Math.Clamp((int)(source.Width * (camera.MotionZoneX + camera.MotionZoneWidth)), x0 + 1, source.Width);
        int y1 = Math.Clamp((int)(source.Height * (camera.MotionZoneY + camera.MotionZoneHeight)), y0 + 1, source.Height);
        const int step = 4;
        var current = new byte[((x1 - x0 + step - 1) / step) * ((y1 - y0 + step - 1) / step)];
        int index = 0;
        for (int y = y0; y < y1; y += step)
            for (int x = x0; x < x1; x += step)
            {
                Color c = source.GetPixel(x, y);
                current[index++] = (byte)((c.R * 30 + c.G * 59 + c.B * 11) / 100);
            }

        if (_previous == null || _previous.Length != current.Length) { _previous = current; return false; }
        int changed = 0;
        for (int i = 0; i < current.Length; i++) if (Math.Abs(current[i] - _previous[i]) >= 24) changed++;
        _previous = current;
        double changedRatio = current.Length == 0 ? 0 : (double)changed / current.Length;
        double requiredRatio = Math.Clamp(.121 - camera.MotionSensitivity * .0011, .011, .12);
        return changedRatio >= requiredRatio;
    }

    public void Reset() => _previous = null;
}
