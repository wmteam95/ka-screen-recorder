using System;
using System.Drawing;
using System.Runtime.InteropServices;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace KAScreenRecorder.Recording;

/// <summary>
/// Ekranni videokarta orqali olish (DXGI Desktop Duplication).
/// Ekranda o'zgarish bo'lmasa, yangi kadr kelmaydi — shunda eski tasvir qayta ishlatiladi va kompyuter dam oladi.
/// Butun monitor tasviri xotirada saqlanadi (Clean), kerakli qism undan qirqib olinadi.
/// </summary>
public sealed class DxgiCapture : IDisposable
{
    private readonly Rectangle _monitor;
    private IDXGIAdapter1? _adapter;
    private IDXGIOutput1? _output;
    private ID3D11Device? _device;
    private ID3D11DeviceContext? _ctx;
    private IDXGIOutputDuplication? _dup;
    private ID3D11Texture2D? _staging;
    private readonly int _w, _h;

    /// <summary>Butun monitor tasviri (BGRA, qator uzunligi = W*4).</summary>
    public readonly byte[] Clean;
    public int Width => _w;
    public int Height => _h;
    public Rectangle Bounds => _monitor;
    public bool HasImage { get; private set; }

    private DxgiCapture(Rectangle monitor)
    {
        _monitor = monitor;
        _w = monitor.Width;
        _h = monitor.Height;
        Clean = new byte[_w * _h * 4];
    }

    /// <summary>Monitor uchun DXGI ni tayyorlaydi. Ishlamasa null (shunda eski GDI usuli ishlatiladi).</summary>
    public static DxgiCapture? TryCreate(Rectangle monitor)
    {
        var c = new DxgiCapture(monitor);
        try
        {
            if (c.Init()) return c;
        }
        catch (Exception ex) { Log.Write("DXGI ishga tushmadi: " + ex.Message); }
        c.Dispose();
        return null;
    }

    private bool Init()
    {
        ReleaseAll();
        using var factory = DXGI.CreateDXGIFactory1<IDXGIFactory1>();
        for (uint a = 0; factory.EnumAdapters1(a, out var adapter).Success; a++)
        {
            for (uint o = 0; adapter.EnumOutputs(o, out var output).Success; o++)
            {
                var d = output.Description;
                var r = d.DesktopCoordinates;
                if (r.Left == _monitor.Left && r.Top == _monitor.Top && r.Right == _monitor.Right && r.Bottom == _monitor.Bottom)
                {
                    if (d.Rotation != ModeRotation.Identity && d.Rotation != ModeRotation.Unspecified)
                    {
                        Log.Write("DXGI: monitor burilgan — GDI ishlatiladi");
                        output.Dispose();
                        adapter.Dispose();
                        return false;
                    }
                    _adapter = adapter;
                    _output = output.QueryInterface<IDXGIOutput1>();
                    output.Dispose();
                    var levels = new[] { FeatureLevel.Level_11_1, FeatureLevel.Level_11_0, FeatureLevel.Level_10_1, FeatureLevel.Level_10_0 };
                    D3D11.D3D11CreateDevice(_adapter, DriverType.Unknown, DeviceCreationFlags.BgraSupport, levels, out _device, out _ctx).CheckError();
                    _dup = _output.DuplicateOutput(_device);
                    var desc = new Texture2DDescription
                    {
                        Width = (uint)_w,
                        Height = (uint)_h,
                        MipLevels = 1,
                        ArraySize = 1,
                        Format = Format.B8G8R8A8_UNorm,
                        SampleDescription = new SampleDescription(1, 0),
                        Usage = ResourceUsage.Staging,
                        BindFlags = BindFlags.None,
                        CPUAccessFlags = CpuAccessFlags.Read,
                        MiscFlags = ResourceOptionFlags.None,
                    };
                    _staging = _device!.CreateTexture2D(desc);
                    Log.Write($"DXGI tayyor: {_monitor.Width}x{_monitor.Height}");
                    return true;
                }
                output.Dispose();
            }
            adapter.Dispose();
        }
        Log.Write("DXGI: monitor topilmadi");
        return false;
    }

    /// <summary>
    /// Yangi kadrni kutadi (timeout ms). Ekran yangilangan bo'lsa Clean ga ko'chiradi va true qaytaradi.
    /// O'zgarish bo'lmasa false. Jiddiy xato bo'lsa istisno otadi (unda GDI ga o'tiladi).
    /// </summary>
    public unsafe bool Acquire(int timeoutMs)
    {
        if (_dup == null && !Init()) throw new Exception("DXGI qayta ishga tushmadi");
        var res = _dup!.AcquireNextFrame((uint)timeoutMs, out var info, out var resource);
        if (res.Code == Vortice.DXGI.ResultCode.WaitTimeout.Code) return false;
        if (res.Code == Vortice.DXGI.ResultCode.AccessLost.Code)
        {
            // Ekran rejimi o'zgardi (UAC oynasi, o'yin va h.k.) — qaytadan ulanamiz
            resource?.Dispose();
            ReleaseAll();
            if (!Init()) throw new Exception("DXGI: kirish yo'qoldi");
            return false;
        }
        res.CheckError();
        try
        {
            if (info.LastPresentTime == 0 && HasImage) return false; // faqat kursor qimirladi
            using var tex = resource!.QueryInterface<ID3D11Texture2D>();
            _ctx!.CopyResource(_staging!, tex);
            var map = _ctx.Map(_staging!, 0, MapMode.Read, Vortice.Direct3D11.MapFlags.None);
            try
            {
                var rowBytes = _w * 4;
                var pitch = (int)map.RowPitch;
                fixed (byte* dst = Clean)
                {
                    var src = (byte*)map.DataPointer;
                    if (pitch == rowBytes) Buffer.MemoryCopy(src, dst, Clean.Length, (long)rowBytes * _h);
                    else
                        for (var y = 0; y < _h; y++)
                            Buffer.MemoryCopy(src + (long)y * pitch, dst + (long)y * rowBytes, rowBytes, rowBytes);
                }
            }
            finally { _ctx.Unmap(_staging!, 0); }
            HasImage = true;
            return true;
        }
        finally
        {
            resource?.Dispose();
            try { _dup.ReleaseFrame(); } catch { /* */ }
        }
    }

    /// <summary>Clean dan to'rtburchak qismni nishon buferga (qator uzunligi dstW*4) ko'chiradi. Monitor tashqarisi qora.</summary>
    public unsafe void CopyRect(IntPtr dst, int dstW, int dstH, int screenX, int screenY)
    {
        var dstRow = dstW * 4;
        var sx = screenX - _monitor.Left;
        var sy = screenY - _monitor.Top;
        var full = sx >= 0 && sy >= 0 && sx + dstW <= _w && sy + dstH <= _h;
        var d = (byte*)dst;
        if (!full) new Span<byte>(d, dstRow * dstH).Clear();
        int x0 = Math.Max(0, sx), y0 = Math.Max(0, sy);
        int x1 = Math.Min(_w, sx + dstW), y1 = Math.Min(_h, sy + dstH);
        if (x1 <= x0 || y1 <= y0) return;
        var n = (x1 - x0) * 4;
        fixed (byte* src = Clean)
        {
            for (var y = y0; y < y1; y++)
                Buffer.MemoryCopy(src + ((long)y * _w + x0) * 4, d + ((long)(y - sy) * dstW + (x0 - sx)) * 4, n, n);
        }
    }

    /// <summary>Boshlang'ich tasvir (DXGI hali kadr bermagan bo'lsa) — GDI bilan bir marta olinadi.</summary>
    public void SeedFromGdi()
    {
        var screenDc = Native.GetDC(IntPtr.Zero);
        var memDc = Native.CreateCompatibleDC(screenDc);
        var bmi = new Native.BITMAPINFOHEADER { biSize = Marshal.SizeOf<Native.BITMAPINFOHEADER>(), biWidth = _w, biHeight = -_h, biPlanes = 1, biBitCount = 32 };
        var dib = Native.CreateDIBSection(screenDc, ref bmi, 0, out var bits, IntPtr.Zero, 0);
        var old = Native.SelectObject(memDc, dib);
        Native.BitBlt(memDc, 0, 0, _w, _h, screenDc, _monitor.Left, _monitor.Top, Native.SRCCOPY);
        Native.GdiFlush();
        Marshal.Copy(bits, Clean, 0, Clean.Length);
        Native.SelectObject(memDc, old);
        Native.DeleteObject(dib);
        Native.DeleteDC(memDc);
        Native.ReleaseDC(IntPtr.Zero, screenDc);
        HasImage = true;
    }

    private void ReleaseAll()
    {
        try { _dup?.Dispose(); } catch { /* */ }
        try { _staging?.Dispose(); } catch { /* */ }
        try { _ctx?.Dispose(); } catch { /* */ }
        try { _device?.Dispose(); } catch { /* */ }
        try { _output?.Dispose(); } catch { /* */ }
        try { _adapter?.Dispose(); } catch { /* */ }
        _dup = null; _staging = null; _ctx = null; _device = null; _output = null; _adapter = null;
    }

    public void Dispose() => ReleaseAll();
}
