using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace BitcraftBot.Perception.Capture;

// Relit une capture PNG (v0.5.0 : écrans à classer, tests).
public static class FrameLoader
{
    public static async Task<Frame> LoadAsync(string path)
    {
        var bytes = await File.ReadAllBytesAsync(path);
        using var stream = new InMemoryRandomAccessStream();
        await stream.WriteAsync(bytes.AsBuffer());
        stream.Seek(0);
        var decoder = await BitmapDecoder.CreateAsync(stream);
        var data = await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, new BitmapTransform(),
            ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);
        int width = (int)decoder.PixelWidth, height = (int)decoder.PixelHeight;
        return new Frame
        {
            Pixels = data.DetachPixelData(),
            Width = width,
            Height = height,
            CapturedAt = File.GetLastWriteTime(path),
            Source = new ScreenRect(0, 0, width, height),
        };
    }
}
