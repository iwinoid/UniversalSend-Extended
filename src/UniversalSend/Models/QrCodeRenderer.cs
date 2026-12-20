using System;
using System.Runtime.InteropServices.WindowsRuntime;
using UniversalSend.Models.Protocol;
using Windows.UI.Xaml.Media.Imaging;

namespace UniversalSend.Models
{
    public static class QrCodeRenderer
    {
        public static WriteableBitmap Render(string text, int maxPixelSize = 280)
        {
            var matrix = QrCodeEncoder.EncodeText(text);
            const int quiet = 4;
            var units = matrix.Size + quiet * 2;
            var scale = Math.Max(2, maxPixelSize / units);
            var pixels = units * scale;
            var bitmap = new WriteableBitmap(pixels, pixels);
            var buffer = new byte[pixels * pixels * 4];
            for (var y = 0; y < pixels; y++)
            {
                for (var x = 0; x < pixels; x++)
                {
                    var mx = x / scale - quiet;
                    var my = y / scale - quiet;
                    var dark = mx >= 0 && my >= 0 && mx < matrix.Size && my < matrix.Size && matrix.IsDark(mx, my);
                    var value = dark ? (byte)0 : (byte)255;
                    var offset = (y * pixels + x) * 4;
                    buffer[offset] = value;
                    buffer[offset + 1] = value;
                    buffer[offset + 2] = value;
                    buffer[offset + 3] = 255;
                }
            }
            using (var stream = bitmap.PixelBuffer.AsStream())
            {
                stream.Write(buffer, 0, buffer.Length);
            }
            bitmap.Invalidate();
            return bitmap;
        }
    }
}
