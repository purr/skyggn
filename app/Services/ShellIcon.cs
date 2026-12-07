using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace Skyggn.Services;

// windows' own icon for a file, as explorer draws it when a thumbnail handler has no picture
public static partial class ShellIcon
{
    private const int IconOnly = 0x4;  // SIIGBF_ICONONLY

    // at most size x size, as top-down premultiplied bgra pixels like the engine's thumbnails
    public static unsafe (byte[] Pixels, int Width, int Height) Pixels(string path, int size)
    {
        Marshal.ThrowExceptionForHR(
            SHCreateItemFromParsingName(path, IntPtr.Zero, typeof(IShellItemImageFactory).GUID, out var factory));
        Marshal.ThrowExceptionForHR(factory.GetImage(new NativeSize(size, size), IconOnly, out var bitmap));
        try
        {
            if (GetObjectW(bitmap, sizeof(NativeBitmap), out var info) == 0)
            {
                throw new InvalidOperationException($"no size for the icon of {path}");
            }
            // a negative height asks for the rows top-down
            var header = new BitmapInfoHeader(sizeof(BitmapInfoHeader), info.Width, -info.Height, 1, 32);
            var pixels = new byte[info.Width * info.Height * 4];
            var screen = GetDC(IntPtr.Zero);
            try
            {
                fixed (byte* bits = pixels)
                {
                    if (GetDIBits(screen, bitmap, 0, (uint)info.Height, bits, ref header, 0) == 0)
                    {
                        throw new InvalidOperationException($"no pixels for the icon of {path}");
                    }
                }
            }
            finally
            {
                ReleaseDC(IntPtr.Zero, screen);
            }
            // windows hands icons over with straight alpha; the preview's bitmap expects premultiplied
            for (var i = 0; i < pixels.Length; i += 4)
            {
                var alpha = pixels[i + 3];
                pixels[i] = (byte)(pixels[i] * alpha / 255);
                pixels[i + 1] = (byte)(pixels[i + 1] * alpha / 255);
                pixels[i + 2] = (byte)(pixels[i + 2] * alpha / 255);
            }
            return (pixels, info.Width, info.Height);
        }
        finally
        {
            DeleteObject(bitmap);
        }
    }

    [GeneratedComInterface]
    [Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b")]
    internal partial interface IShellItemImageFactory
    {
        [PreserveSig]
        int GetImage(NativeSize size, int flags, out IntPtr bitmap);
    }

    [StructLayout(LayoutKind.Sequential)]
    internal readonly record struct NativeSize(int Width, int Height);

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct BitmapInfoHeader(int Size, int Width, int Height, short Planes, short BitCount,
        int Compression = 0, int SizeImage = 0, int XPelsPerMeter = 0, int YPelsPerMeter = 0, int ColorsUsed = 0,
        int ColorsImportant = 0);

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct NativeBitmap
    {
        public readonly int Type;
        public readonly int Width;
        public readonly int Height;
        public readonly int WidthBytes;
        public readonly short Planes;
        public readonly short BitsPixel;
        public readonly IntPtr Bits;
    }

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SHCreateItemFromParsingName(string path, IntPtr bindContext, in Guid iid,
        out IShellItemImageFactory item);

    [LibraryImport("gdi32.dll")]
    private static partial int GetObjectW(IntPtr handle, int size, out NativeBitmap bitmap);

    [LibraryImport("gdi32.dll")]
    private static unsafe partial int GetDIBits(IntPtr dc, IntPtr bitmap, uint start, uint lines, byte* bits,
        ref BitmapInfoHeader info, uint usage);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteObject(IntPtr handle);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetDC(IntPtr window);

    [LibraryImport("user32.dll")]
    private static partial int ReleaseDC(IntPtr window, IntPtr dc);
}
