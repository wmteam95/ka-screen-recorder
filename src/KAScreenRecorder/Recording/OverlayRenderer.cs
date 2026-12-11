using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Text;

namespace KAScreenRecorder.Recording;

/// <summary>Kadr ustiga kursor, bosish effekti, kursor halqasi/spotlight va hotkey "pill"ini chizadi. Faqat yozish oqimidan chaqiriladi.</summary>
public sealed class OverlayRenderer : IDisposable
{
    private readonly RecordOptions _o;
    private readonly float _scale;
    private readonly List<ClickPress> _clicks = new();
    private readonly Dictionary<IntPtr, (int x, int y)> _hotspots = new();
    private readonly Font _keyFont;
    private readonly Font _plusFont;

    // Hotkey holati
    private string[]? _keyParts;
    private TimeSpan _keyAt;
    private int _keyCount;

    // .srt uchun
    private readonly List<(TimeSpan start, TimeSpan end, string text)> _srt = new();

    public volatile bool CursorHighlight;
    private const int ClickMs = 450;

    public OverlayRenderer(RecordOptions o, int srcHeight)
    {
        _o = o;
        var size = o.KeySize switch { "s" => 0.8f, "l" => 1.3f, _ => 1f };
        _scale = Math.Max(0.5f, srcHeight / 1080f);
        _keyFont = new Font("Segoe UI Semibold", 30f * _scale * size, FontStyle.Regular, GraphicsUnit.Pixel);
        _plusFont = new Font("Segoe UI", 26f * _scale * size, FontStyle.Bold, GraphicsUnit.Pixel);
        CursorHighlight = o.CursorMode != "none";
    }

    public void Dispose()
    {
        _keyFont.Dispose();
        _plusFont.Dispose();
    }

    public void AddKey(KeyPress k)
    {
        var text = string.Join(" + ", k.Parts);
        var dur = TimeSpan.FromMilliseconds(_o.KeyMs);
        if (_keyParts != null && string.Join(" + ", _keyParts) == text && k.At - _keyAt < dur)
        {
            _keyCount++;
            if (_srt.Count > 0)
            {
                var last = _srt[^1];
                _srt[^1] = (last.start, k.At + dur, $"{text}  ×{_keyCount}");
            }
        }
        else
        {
            _keyCount = 1;
            if (_srt.Count > 0 && _srt[^1].end > k.At)
            {
                var last = _srt[^1];
                _srt[^1] = (last.start, k.At, last.text);
            }
            _srt.Add((k.At, k.At + dur, text));
        }
        _keyParts = k.Parts;
        _keyAt = k.At;
    }

    public void AddClick(ClickPress c) => _clicks.Add(c);

    /// <summary>GDI+ bilan chiziladigan qism: spotlight, halqa (kursor ostida).</summary>
    public void DrawUnderCursor(Graphics g, Point cursor, bool cursorVisible)
    {
        if (!CursorHighlight || !cursorVisible) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (_o.CursorMode == "spotlight")
        {
            var r = 170f * _scale;
            using var path = new GraphicsPath { FillMode = FillMode.Alternate };
            var clip = g.VisibleClipBounds;
            path.AddRectangle(clip);
            path.AddEllipse(cursor.X - r, cursor.Y - r, 2 * r, 2 * r);
            using var b = new SolidBrush(Color.FromArgb(140, 0, 0, 0));
            g.FillPath(b, path);
        }
        else
        {
            var r = 26f * _scale;
            using var fill = new SolidBrush(Color.FromArgb(70, 245, 180, 0));
            using var pen = new Pen(Color.FromArgb(200, 245, 180, 0), Math.Max(2f, 4f * _scale));
            g.FillEllipse(fill, cursor.X - r, cursor.Y - r, 2 * r, 2 * r);
            g.DrawEllipse(pen, cursor.X - r, cursor.Y - r, 2 * r, 2 * r);
        }
    }

    /// <summary>Kursorni HDC ga chizadi (GDI). Ko'rinadigan bo'lsa true.</summary>
    public bool DrawCursor(IntPtr hdc, int originX, int originY, out Point pos)
    {
        pos = default;
        var ci = new Native.CURSORINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<Native.CURSORINFO>() };
        if (!Native.GetCursorInfo(ref ci)) return false;
        pos = new Point(ci.ptScreenPos.X - originX, ci.ptScreenPos.Y - originY);
        if ((ci.flags & Native.CURSOR_SHOWING) == 0 || ci.hCursor == IntPtr.Zero) return false;
        if (!_o.ShowCursor) return true;
        if (!_hotspots.TryGetValue(ci.hCursor, out var hs))
        {
            if (Native.GetIconInfo(ci.hCursor, out var ii))
            {
                hs = (ii.xHotspot, ii.yHotspot);
                if (ii.hbmMask != IntPtr.Zero) Native.DeleteObject(ii.hbmMask);
                if (ii.hbmColor != IntPtr.Zero) Native.DeleteObject(ii.hbmColor);
            }
            _hotspots[ci.hCursor] = hs;
        }
        Native.DrawIconEx(hdc, pos.X - hs.x, pos.Y - hs.y, ci.hCursor, 0, 0, 0, IntPtr.Zero, Native.DI_NORMAL);
        return true;
    }

    /// <summary>Kursor ustidan chiziladigan qism: bosish to'lqinlari va hotkey.</summary>
    public void DrawOver(Graphics g, TimeSpan now, int originX, int originY, int width, int height)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        // Bosish effekti
        for (var i = _clicks.Count - 1; i >= 0; i--)
        {
            var c = _clicks[i];
            var age = (now - c.At).TotalMilliseconds;
            if (age > ClickMs || age < -50) { _clicks.RemoveAt(i); continue; }
            var t = (float)Math.Clamp(age / ClickMs, 0, 1);
            var r = (12f + 26f * t) * _scale;
            var alpha = (int)(230 * (1 - t));
            var col = c.Right ? Color.FromArgb(59, 130, 246) : Color.FromArgb(245, 180, 0);
            float x = c.X - originX, y = c.Y - originY;
            using var fill = new SolidBrush(Color.FromArgb(alpha / 3, col));
            using var pen = new Pen(Color.FromArgb(alpha, col), Math.Max(2f, 3.5f * _scale));
            g.FillEllipse(fill, x - r, y - r, 2 * r, 2 * r);
            g.DrawEllipse(pen, x - r, y - r, 2 * r, 2 * r);
        }

        // Hotkey
        if (_keyParts != null)
        {
            var age = (now - _keyAt).TotalMilliseconds;
            if (age > _o.KeyMs) { _keyParts = null; return; }
            var fade = age > _o.KeyMs - 200 ? (float)((_o.KeyMs - age) / 200.0) : 1f;
            DrawKeys(g, width, height, Math.Clamp(fade, 0f, 1f));
        }
    }

    private void DrawKeys(Graphics g, int width, int height, float fade)
    {
        var parts = _keyParts!;
        float padX = 14f * _scale, padY = 8f * _scale, gap = 10f * _scale, outer = 14f * _scale;
        var sizes = new List<SizeF>();
        float total = 0, capH = 0;
        var plus = g.MeasureString("+", _plusFont);
        for (var i = 0; i < parts.Length; i++)
        {
            var s = g.MeasureString(parts[i], _keyFont);
            var w = Math.Max(s.Width + padX * 2, s.Height + padY);
            sizes.Add(new SizeF(w, s.Height + padY * 2));
            total += w;
            capH = Math.Max(capH, s.Height + padY * 2);
            if (i > 0) total += plus.Width + gap * 2 - 8f * _scale;
        }
        string? count = _keyCount > 1 ? "×" + _keyCount.ToString(CultureInfo.InvariantCulture) : null;
        var countSize = count != null ? g.MeasureString(count, _keyFont) : SizeF.Empty;
        if (count != null) total += countSize.Width + gap;

        var boxW = total + outer * 2;
        var boxH = capH + outer * 2;
        var margin = 40f * _scale;
        float bx = _o.KeyPos switch
        {
            "bottom-left" => margin,
            "bottom-right" => width - boxW - margin,
            _ => (width - boxW) / 2,
        };
        float by = _o.KeyPos == "top-center" ? margin : height - boxH - margin;

        int A(int a) => (int)(a * fade);
        using (var bg = new SolidBrush(Color.FromArgb(A(225), 17, 19, 24)))
        using (var path = Rounded(new RectangleF(bx, by, boxW, boxH), 14f * _scale))
            g.FillPath(bg, path);

        using var capBg = new SolidBrush(Color.FromArgb(A(255), 45, 50, 60));
        using var capBorder = new Pen(Color.FromArgb(A(255), 69, 75, 87), Math.Max(1f, 1.5f * _scale));
        using var capShadow = new SolidBrush(Color.FromArgb(A(255), 32, 36, 44));
        using var white = new SolidBrush(Color.FromArgb(A(255), 255, 255, 255));
        using var grey = new SolidBrush(Color.FromArgb(A(255), 139, 148, 163));
        using var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

        var x = bx + outer;
        var y = by + outer;
        for (var i = 0; i < parts.Length; i++)
        {
            if (i > 0)
            {
                var px = x + gap - 4f * _scale;
                g.DrawString("+", _plusFont, grey, new RectangleF(px, y, plus.Width, capH), fmt);
                x = px + plus.Width + gap - 4f * _scale;
            }
            var w = sizes[i].Width;
            var rect = new RectangleF(x, y, w, capH);
            using (var sh = Rounded(new RectangleF(x, y + 3f * _scale, w, capH), 7f * _scale)) g.FillPath(capShadow, sh);
            using (var cap = Rounded(new RectangleF(x, y, w, capH - 3f * _scale), 7f * _scale))
            {
                g.FillPath(capBg, cap);
                g.DrawPath(capBorder, cap);
            }
            g.DrawString(parts[i], _keyFont, white, new RectangleF(x, y, w, capH - 3f * _scale), fmt);
            x += w;
        }
        if (count != null)
            g.DrawString(count, _keyFont, grey, new RectangleF(x + gap, y, countSize.Width, capH), fmt);
    }

    private static GraphicsPath Rounded(RectangleF r, float rad)
    {
        var p = new GraphicsPath();
        var d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    public string BuildSrt()
    {
        var sb = new StringBuilder();
        var n = 1;
        foreach (var (start, end, text) in _srt)
        {
            if (end <= start) continue;
            sb.Append(n++).Append("\r\n")
              .Append(Ts(start)).Append(" --> ").Append(Ts(end)).Append("\r\n")
              .Append(text).Append("\r\n\r\n");
        }
        return sb.ToString();
    }

    public int SrtCount => _srt.Count;

    private static string Ts(TimeSpan t) =>
        $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00},{t.Milliseconds:000}";
}
