using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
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
    private readonly Dictionary<IntPtr, (int hx, int hy, int w, int h)> _cursors = new();
    private readonly Font _keyFont;
    private readonly Font _plusFont;
    private readonly Color _hl, _left, _right;
    private Bitmap? _glow;

    // Hotkey holati
    private string[]? _keyParts;
    private TimeSpan _keyAt;
    private int _keyCount;

    // Ushlab turish
    private TimeSpan? _leftDownAt, _rightDownAt;
    private bool _holdVisible;

    // .srt uchun
    private readonly List<(TimeSpan start, TimeSpan end, string text)> _srt = new();

    public volatile bool CursorHighlight;
    private const int ClickMs = 600;
    private const int HoldDelayMs = 150;

    public OverlayRenderer(RecordOptions o, int srcHeight)
    {
        _o = o;
        var size = o.KeySize switch { "s" => 0.8f, "l" => 1.3f, _ => 1f };
        _scale = Math.Max(0.5f, srcHeight / 1080f);
        _keyFont = new Font("Segoe UI Semibold", 30f * _scale * size, FontStyle.Regular, GraphicsUnit.Pixel);
        _plusFont = new Font("Segoe UI", 26f * _scale * size, FontStyle.Bold, GraphicsUnit.Pixel);
        CursorHighlight = o.MouseStyle != "none";
        _hl = ParseColor(o.HlColor, Color.FromArgb(245, 180, 0));
        _left = ParseColor(o.LeftColor, Color.FromArgb(229, 72, 77));
        _right = ParseColor(o.RightColor, Color.FromArgb(59, 130, 246));
        if (o.MouseStyle == "glow") _glow = MakeGlow();
    }

    public void Dispose()
    {
        _keyFont.Dispose();
        _plusFont.Dispose();
        _glow?.Dispose();
    }

    public static Color ParseColor(string hex, Color fallback)
    {
        try
        {
            hex = hex.Trim().TrimStart('#');
            if (hex.Length != 6) return fallback;
            var n = Convert.ToInt32(hex, 16);
            return Color.FromArgb((n >> 16) & 255, (n >> 8) & 255, n & 255);
        }
        catch { return fallback; }
    }

    /// <summary>Yumshoq yorug'lik tasviri — bir marta tayyorlanadi, har kadrda faqat joylashtiriladi.</summary>
    private Bitmap MakeGlow()
    {
        var d = Math.Max(8, (int)(_o.HlSize * _scale));
        var bmp = new Bitmap(d, d, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = new GraphicsPath();
        path.AddEllipse(0, 0, d, d);
        var a = (int)Math.Clamp(_o.HlOpacity * 2.55, 0, 255);
        using var br = new PathGradientBrush(path)
        {
            CenterColor = Color.FromArgb(a, _hl),
            SurroundColors = new[] { Color.FromArgb(0, _hl) },
            Blend = new Blend { Factors = new[] { 0f, 0.45f, 0.85f, 1f }, Positions = new[] { 0f, 0.35f, 0.65f, 1f } },
        };
        g.FillEllipse(br, 0, 0, d, d);
        return bmp;
    }

    /// <summary>Animatsiya davom etyaptimi (o'zgarmagan kadrni qayta ishlatish mumkinmi yo'qligini bilish uchun).</summary>
    public bool IsAnimating(TimeSpan now) => _clicks.Count > 0 || _keyParts != null || _holdVisible;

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

    /// <summary>Kursor ostidagi effekt: yumshoq yorug'lik, halqa yoki spotlight.</summary>
    public void DrawUnderCursor(Graphics g, Point cursor, bool cursorVisible)
    {
        if (!CursorHighlight || !cursorVisible) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = _o.HlSize * _scale / 2f;
        var op = Math.Clamp(_o.HlOpacity / 100f, 0f, 1f);
        switch (_o.MouseStyle)
        {
            case "glow":
                if (_glow != null)
                {
                    g.CompositingQuality = CompositingQuality.HighSpeed;
                    g.DrawImageUnscaled(_glow, (int)(cursor.X - _glow.Width / 2f), (int)(cursor.Y - _glow.Height / 2f));
                }
                break;
            case "ring":
            {
                var rr = r * 0.7f;
                using var fill = new SolidBrush(Color.FromArgb((int)(255 * op * 0.45f), _hl));
                using var pen = new Pen(Color.FromArgb((int)(255 * Math.Min(1f, op + 0.35f)), _hl), Math.Max(2f, 3.5f * _scale));
                g.FillEllipse(fill, cursor.X - rr, cursor.Y - rr, 2 * rr, 2 * rr);
                g.DrawEllipse(pen, cursor.X - rr, cursor.Y - rr, 2 * rr, 2 * rr);
                break;
            }
            case "spot":
            {
                var sr = r * 1.6f;
                using var path = new GraphicsPath { FillMode = FillMode.Alternate };
                path.AddRectangle(g.VisibleClipBounds);
                path.AddEllipse(cursor.X - sr, cursor.Y - sr, 2 * sr, 2 * sr);
                using var b = new SolidBrush(Color.FromArgb((int)(255 * (0.25f + op * 0.6f)), 0, 0, 0));
                g.FillPath(b, path);
                break;
            }
        }
    }

    /// <summary>Kursorni HDC ga chizadi (GDI), kerak bo'lsa kattalashtirib. "Nuqta" uslubida kursor chizilmaydi.</summary>
    public bool DrawCursor(IntPtr hdc, int originX, int originY, out Point pos, out IntPtr handle)
    {
        pos = default;
        handle = IntPtr.Zero;
        var ci = new Native.CURSORINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<Native.CURSORINFO>() };
        if (!Native.GetCursorInfo(ref ci)) return false;
        pos = new Point(ci.ptScreenPos.X - originX, ci.ptScreenPos.Y - originY);
        handle = ci.hCursor;
        if ((ci.flags & Native.CURSOR_SHOWING) == 0 || ci.hCursor == IntPtr.Zero) return false;
        if (!_o.ShowCursor || (CursorHighlight && _o.MouseStyle == "dot")) return true;
        if (!_cursors.TryGetValue(ci.hCursor, out var c))
        {
            c = (0, 0, 32, 32);
            if (Native.GetIconInfo(ci.hCursor, out var ii))
            {
                c.hx = ii.xHotspot; c.hy = ii.yHotspot;
                if (ii.hbmColor != IntPtr.Zero && Native.GetObject(ii.hbmColor, System.Runtime.InteropServices.Marshal.SizeOf<Native.BITMAP>(), out var bc) != 0)
                { c.w = bc.bmWidth; c.h = bc.bmHeight; }
                else if (ii.hbmMask != IntPtr.Zero && Native.GetObject(ii.hbmMask, System.Runtime.InteropServices.Marshal.SizeOf<Native.BITMAP>(), out var bm) != 0)
                { c.w = bm.bmWidth; c.h = bm.bmHeight / 2; }
                if (ii.hbmMask != IntPtr.Zero) Native.DeleteObject(ii.hbmMask);
                if (ii.hbmColor != IntPtr.Zero) Native.DeleteObject(ii.hbmColor);
            }
            _cursors[ci.hCursor] = c;
        }
        var s = _o.CursorScale / 100f;
        if (Math.Abs(s - 1f) < 0.01f)
            Native.DrawIconEx(hdc, pos.X - c.hx, pos.Y - c.hy, ci.hCursor, 0, 0, 0, IntPtr.Zero, Native.DI_NORMAL);
        else
            Native.DrawIconEx(hdc, pos.X - (int)(c.hx * s), pos.Y - (int)(c.hy * s), ci.hCursor, (int)(c.w * s), (int)(c.h * s), 0, IntPtr.Zero, Native.DI_NORMAL);
        return true;
    }

    /// <summary>Tugmalar bosib turilganini tekshiradi (sudrash belgisi uchun).</summary>
    public void UpdateButtons(TimeSpan now)
    {
        bool l = (Native.GetAsyncKeyState(0x01) & 0x8000) != 0;
        bool r = (Native.GetAsyncKeyState(0x02) & 0x8000) != 0;
        _leftDownAt = l ? _leftDownAt ?? now : null;
        _rightDownAt = r ? _rightDownAt ?? now : null;
    }

    /// <summary>Kursor ustidan chiziladigan qism: bosish to'lqinlari va hotkey.</summary>
    public void DrawOver(Graphics g, TimeSpan now, int originX, int originY, int width, int height)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        // Bosish effekti: ikki qavat to'lqin
        for (var i = _clicks.Count - 1; i >= 0; i--)
        {
            var c = _clicks[i];
            var age = (now - c.At).TotalMilliseconds;
            if (age > ClickMs || age < -50) { _clicks.RemoveAt(i); continue; }
            var k = (float)Math.Clamp(age / ClickMs, 0, 1);
            var col = c.Right ? _right : _left;
            float x = c.X - originX, y = c.Y - originY;
            foreach (var delay in new[] { 0f, 0.25f })
            {
                var kk = Math.Clamp((k - delay) / (1 - delay), 0f, 1f);
                if (kk <= 0) continue;
                var r = (8f + 30f * kk) * _scale;
                using var pen = new Pen(Color.FromArgb((int)(230 * (1 - kk)), col), Math.Max(2f, 3f * _scale));
                if (delay == 0f)
                {
                    using var fill = new SolidBrush(Color.FromArgb((int)(46 * (1 - kk)), col));
                    g.FillEllipse(fill, x - r, y - r, 2 * r, 2 * r);
                }
                g.DrawEllipse(pen, x - r, y - r, 2 * r, 2 * r);
            }
        }

        // Ushlab turish (sudrash) belgisi va "Nuqta" uslubi
        Native.GetCursorPos(out var cp);
        float cx = cp.X - originX, cy = cp.Y - originY;
        _holdVisible = false;
        if (_o.HoldEffect)
        {
            var held = _leftDownAt.HasValue && (now - _leftDownAt.Value).TotalMilliseconds > HoldDelayMs ? _left
                     : _rightDownAt.HasValue && (now - _rightDownAt.Value).TotalMilliseconds > HoldDelayMs ? _right : (Color?)null;
            if (held.HasValue)
            {
                _holdVisible = true;
                var r = 15f * _scale;
                using var fill = new SolidBrush(Color.FromArgb(90, held.Value));
                using var pen = new Pen(Color.FromArgb(240, held.Value), Math.Max(2f, 3f * _scale));
                g.FillEllipse(fill, cx - r, cy - r, 2 * r, 2 * r);
                g.DrawEllipse(pen, cx - r, cy - r, 2 * r, 2 * r);
            }
        }
        if (CursorHighlight && _o.MouseStyle == "dot")
        {
            var r = 9f * _scale * _o.CursorScale / 100f;
            using var fill = new SolidBrush(_hl);
            using var pen = new Pen(Color.White, Math.Max(1.5f, 2f * _scale));
            g.FillEllipse(fill, cx - r, cy - r, 2 * r, 2 * r);
            g.DrawEllipse(pen, cx - r, cy - r, 2 * r, 2 * r);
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
