using System.Runtime.InteropServices;
using Windows.Graphics.Imaging;

namespace FrameCam.Services;

/// <summary>
/// 把 SoftwareBitmap 拆成托管 BGRA 数组。
/// USB 摄像头通常只吐 NV12 / YUY2 / MJPG，所以这里必须自己完成 YUV → BGRA 的转换，
/// 不能指望 SoftwareBitmap.Convert 全都能处理。
/// </summary>
public static class PixelReader
{
    [ComImport]
    [Guid("5b0d3235-4dba-4d44-865e-8f1d0e4fd04d")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMemoryBufferByteAccess
    {
        [PreserveSig]
        int GetBuffer(out IntPtr buffer, out uint capacity);
    }

    public static bool TryRead(SoftwareBitmap bitmap, out byte[] pixels, out int width, out int height, out int stride)
    {
        pixels = Array.Empty<byte>();
        width = bitmap.PixelWidth;
        height = bitmap.PixelHeight;
        stride = width * 4;

        try
        {
            switch (bitmap.BitmapPixelFormat)
            {
                case BitmapPixelFormat.Bgra8:
                    return TryReadPlane0(bitmap, out pixels, out width, out height, out stride, swapRedBlue: false);

                case BitmapPixelFormat.Rgba8:
                    return TryReadPlane0(bitmap, out pixels, out width, out height, out stride, swapRedBlue: true);

                case BitmapPixelFormat.Nv12:
                    return TryReadNv12(bitmap, out pixels, out width, out height, out stride);

                case BitmapPixelFormat.Yuy2:
                    return TryReadYuy2(bitmap, out pixels, out width, out height, out stride);

                default:
                {
                    // 兜底：先转 BGRA8 再读（Gray8 之类能走通就走通）
                    using var converted = SoftwareBitmap.Convert(bitmap, BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore);
                    return TryReadPlane0(converted, out pixels, out width, out height, out stride, swapRedBlue: false);
                }
            }
        }
        catch
        {
            return false;
        }
    }

    private static bool TryReadPlane0(SoftwareBitmap bitmap, out byte[] pixels, out int width, out int height,
        out int stride, bool swapRedBlue)
    {
        pixels = Array.Empty<byte>();
        width = bitmap.PixelWidth;
        height = bitmap.PixelHeight;
        stride = width * 4;

        using var buffer = bitmap.LockBuffer(BitmapBufferAccessMode.Read);
        var desc = buffer.GetPlaneDescription(0);
        using var reference = buffer.CreateReference();
        if (!TryGetPointer(reference, out IntPtr source, out uint capacity)) return false;

        int srcStride = desc.Stride;
        int rowBytes = width * 4;
        var dst = new byte[rowBytes * height];

        unsafe
        {
            byte* src = (byte*)source + desc.StartIndex;

            if (!swapRedBlue)
            {
                for (int y = 0; y < height; y++)
                {
                    Marshal.Copy((IntPtr)(src + (long)y * srcStride), dst, y * rowBytes, rowBytes);
                }
            }
            else
            {
                for (int y = 0; y < height; y++)
                {
                    byte* row = src + (long)y * srcStride;
                    int o = y * rowBytes;
                    for (int x = 0; x < width; x++)
                    {
                        byte* p = row + x * 4;
                        dst[o] = p[2];
                        dst[o + 1] = p[1];
                        dst[o + 2] = p[0];
                        dst[o + 3] = 255;
                        o += 4;
                    }
                }
            }
        }

        pixels = dst;
        stride = rowBytes;
        return true;
    }

    private static bool TryReadNv12(SoftwareBitmap bitmap, out byte[] pixels, out int width, out int height, out int stride)
    {
        pixels = Array.Empty<byte>();
        width = bitmap.PixelWidth;
        height = bitmap.PixelHeight;
        stride = width * 4;

        using var buffer = bitmap.LockBuffer(BitmapBufferAccessMode.Read);
        using var reference = buffer.CreateReference();
        if (!TryGetPointer(reference, out IntPtr basePtr, out _)) return false;

        var yDesc = buffer.GetPlaneDescription(0);
        var uvDesc = buffer.GetPlaneDescription(1);

        var dst = new byte[width * height * 4];

        unsafe
        {
            byte* src = (byte*)basePtr;

            for (int y = 0; y < height; y++)
            {
                byte* yRow = src + yDesc.StartIndex + (long)y * yDesc.Stride;
                byte* uvRow = src + uvDesc.StartIndex + (long)(y / 2) * uvDesc.Stride;
                int o = y * width * 4;

                for (int x = 0; x < width; x++)
                {
                    int yy = yRow[x];
                    int u = uvRow[(x / 2) * 2] - 128;
                    int v = uvRow[(x / 2) * 2 + 1] - 128;

                    YuvToBgra(yy, u, v, dst, o);
                    o += 4;
                }
            }
        }

        pixels = dst;
        return true;
    }

    private static bool TryReadYuy2(SoftwareBitmap bitmap, out byte[] pixels, out int width, out int height, out int stride)
    {
        pixels = Array.Empty<byte>();
        width = bitmap.PixelWidth;
        height = bitmap.PixelHeight;
        stride = width * 4;

        using var buffer = bitmap.LockBuffer(BitmapBufferAccessMode.Read);
        using var reference = buffer.CreateReference();
        if (!TryGetPointer(reference, out IntPtr basePtr, out _)) return false;

        var desc = buffer.GetPlaneDescription(0);
        var dst = new byte[width * height * 4];

        unsafe
        {
            byte* src = (byte*)basePtr;

            for (int y = 0; y < height; y++)
            {
                byte* row = src + desc.StartIndex + (long)y * desc.Stride;
                int o = y * width * 4;

                for (int x = 0; x < width - 1; x += 2)
                {
                    int i = x * 2;
                    int y0 = row[i];
                    int u = row[i + 1] - 128;
                    int y1 = row[i + 2];
                    int v = row[i + 3] - 128;

                    YuvToBgra(y0, u, v, dst, o);
                    YuvToBgra(y1, u, v, dst, o + 4);
                    o += 8;
                }
            }
        }

        pixels = dst;
        return true;
    }

    private static void YuvToBgra(int y, int u, int v, byte[] dst, int offset)
    {
        int c = y - 16;
        if (c < 0) c = 0;

        int r = (298 * c + 409 * v + 128) >> 8;
        int g = (298 * c - 100 * u - 208 * v + 128) >> 8;
        int b = (298 * c + 516 * u + 128) >> 8;

        dst[offset] = (byte)(b < 0 ? 0 : b > 255 ? 255 : b);
        dst[offset + 1] = (byte)(g < 0 ? 0 : g > 255 ? 255 : g);
        dst[offset + 2] = (byte)(r < 0 ? 0 : r > 255 ? 255 : r);
        dst[offset + 3] = 255;
    }

    private static bool TryGetPointer(object reference, out IntPtr pointer, out uint capacity)
    {
        pointer = IntPtr.Zero;
        capacity = 0;
        try
        {
            var access = (IMemoryBufferByteAccess)reference;
            if (access.GetBuffer(out pointer, out capacity) < 0) return false;
            return pointer != IntPtr.Zero;
        }
        catch
        {
            return false;
        }
    }
}
