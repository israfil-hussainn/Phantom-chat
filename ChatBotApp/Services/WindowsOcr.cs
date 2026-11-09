using System;
using System.IO;
using System.Threading.Tasks;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace ChatBotApp;

/// <summary>
/// Offline OCR using Windows built-in OCR engine (Windows.Media.Ocr).
/// No external dependencies, no CSP issues, works on Windows 10/11.
/// </summary>
public static class WindowsOcr
{
    public static async Task<string> RecognizePngBase64Async(string base64Png)
    {
        try
        {
            var bytes = Convert.FromBase64String(base64Png);
            using var ms = new MemoryStream(bytes);
            var ras = ms.AsRandomAccessStream();
            var decoder = await BitmapDecoder.CreateAsync(ras);
            var bmp = await decoder.GetSoftwareBitmapAsync();

            var engine = OcrEngine.TryCreateFromUserProfileLanguages()
                         ?? OcrEngine.TryCreateFromLanguage(new Windows.Globalization.Language("en"));
            if (engine == null) return "";

            var result = await engine.RecognizeAsync(bmp);
            return result?.Text?.Trim() ?? "";
        }
        catch
        {
            return "";
        }
    }
}
