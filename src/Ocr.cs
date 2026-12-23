using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace ScrapeText
{
    /// <summary>Text recognition using the OCR engine built into Windows (Windows.Media.Ocr).</summary>
    static class Ocr
    {
        const int Padding = 16;            // blank border around the image; text touching the edge reads badly
        const double MaxPixels = 12e6;     // keeps very large selections fast
        const double Upscale = 3.0;

        static readonly ColorMatrix Greyscale = new ColorMatrix(new float[][]
        {
            new float[] { 0.299f, 0.299f, 0.299f, 0, 0 },
            new float[] { 0.587f, 0.587f, 0.587f, 0, 0 },
            new float[] { 0.114f, 0.114f, 0.114f, 0, 0 },
            new float[] { 0, 0, 0, 1, 0 },
            new float[] { 0, 0, 0, 0, 1 }
        });

        public static IList<Language> AvailableLanguages()
        {
            return new List<Language>(OcrEngine.AvailableRecognizerLanguages);
        }

        /// <param name="languageTag">A tag such as "en-US", or "" to follow the Windows language list.</param>
        public static async Task<string> RecognizeAsync(Bitmap image, string languageTag, bool keepLineBreaks)
        {
            OcrEngine engine = CreateEngine(languageTag);
            if (engine == null)
                throw new InvalidOperationException(
                    "No OCR language is installed. Add one in Windows Settings > Time & language > Language & region.");

            using (Bitmap prepared = Prepare(image, (int)OcrEngine.MaxImageDimension))
            using (SoftwareBitmap bitmap = ToSoftwareBitmap(prepared))
            {
                OcrResult result = await ToTask(engine.RecognizeAsync(bitmap));
                string language = engine.RecognizerLanguage.LanguageTag;
                string text = BuildText(result, keepLineBreaks, IsSpaceless(language));
                return UsesSlashedO(language) ? text : FixSlashedZeros(text);
            }
        }

        /// <summary>
        /// Programming fonts draw zero with a slash or dot, which the engine reads as "ø".
        /// Where a word is otherwise all digits ("3øøø"), those are put back to zeros.
        /// </summary>
        static string FixSlashedZeros(string text)
        {
            if (text.IndexOf('\u00F8') < 0 && text.IndexOf('\u00D8') < 0) return text;

            char[] chars = text.ToCharArray();
            int i = 0;
            while (i < chars.Length)
            {
                if (!char.IsLetterOrDigit(chars[i])) { i++; continue; }

                int start = i;
                bool hasSlashed = false, restAreDigits = true;
                for (; i < chars.Length && char.IsLetterOrDigit(chars[i]); i++)
                {
                    if (chars[i] == '\u00F8' || chars[i] == '\u00D8') hasSlashed = true;
                    else if (!char.IsDigit(chars[i])) restAreDigits = false;
                }

                if (hasSlashed && restAreDigits)
                {
                    for (int k = start; k < i; k++)
                        if (chars[k] == '\u00F8' || chars[k] == '\u00D8') chars[k] = '0';
                }
            }
            return new string(chars);
        }

        static bool UsesSlashedO(string languageTag)
        {
            foreach (string prefix in new[] { "da", "nb", "nn", "no", "fo" })
                if (languageTag.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>Copies the pixels of a GDI+ bitmap into the bitmap type the OCR engine takes.</summary>
        static SoftwareBitmap ToSoftwareBitmap(Bitmap bitmap)
        {
            int w = bitmap.Width, h = bitmap.Height;
            byte[] pixels = new byte[w * h * 4];

            BitmapData data = bitmap.LockBits(new Rectangle(0, 0, w, h),
                ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                for (int y = 0; y < h; y++)
                    Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), pixels, y * w * 4, w * 4);
            }
            finally
            {
                bitmap.UnlockBits(data);
            }

            using (DataWriter writer = new DataWriter())
            {
                writer.WriteBytes(pixels);
                return SoftwareBitmap.CreateCopyFromBuffer(writer.DetachBuffer(),
                    BitmapPixelFormat.Bgra8, w, h, BitmapAlphaMode.Premultiplied);
            }
        }

        /// <summary>Lets a Windows Runtime operation be awaited like an ordinary Task.</summary>
        static Task<T> ToTask<T>(IAsyncOperation<T> operation)
        {
            var completion = new TaskCompletionSource<T>();
            operation.Completed = delegate(IAsyncOperation<T> finished, AsyncStatus status)
            {
                try
                {
                    if (status == AsyncStatus.Completed) completion.TrySetResult(finished.GetResults());
                    else if (status == AsyncStatus.Canceled) completion.TrySetCanceled();
                    else completion.TrySetException(finished.ErrorCode);
                }
                catch (Exception ex)
                {
                    completion.TrySetException(ex);
                }
            };
            return completion.Task;
        }

        static OcrEngine CreateEngine(string languageTag)
        {
            OcrEngine engine = null;
            if (!string.IsNullOrEmpty(languageTag))
            {
                try { engine = OcrEngine.TryCreateFromLanguage(new Language(languageTag)); }
                catch (ArgumentException) { }
            }
            if (engine == null) engine = OcrEngine.TryCreateFromUserProfileLanguages();
            if (engine == null)
            {
                foreach (Language language in OcrEngine.AvailableRecognizerLanguages)
                {
                    engine = OcrEngine.TryCreateFromLanguage(language);
                    if (engine != null) break;
                }
            }
            return engine;
        }

        /// <summary>
        /// Makes the capture easier to read: enlarged 3x with bicubic smoothing, converted to
        /// grey, and given a plain border. Screen text is only 10-16 px tall, and in tests over
        /// several fonts, sizes and light/dark themes this gave the fewest misread characters
        /// (unscaled captures were clearly worse, bilinear smoothing too).
        /// </summary>
        static Bitmap Prepare(Bitmap source, int maxDimension)
        {
            int w = source.Width, h = source.Height;

            double scale = Upscale;
            scale = Math.Min(scale, Math.Sqrt(MaxPixels / ((double)w * h)));
            scale = Math.Max(scale, 1.0);
            scale = Math.Min(scale, (maxDimension - 2.0 * Padding) / Math.Max(w, h));

            int scaledW = Math.Max(1, (int)Math.Round(w * scale));
            int scaledH = Math.Max(1, (int)Math.Round(h * scale));

            Bitmap result = new Bitmap(scaledW + 2 * Padding, scaledH + 2 * Padding, PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(result))
            using (ImageAttributes attributes = new ImageAttributes())
            {
                // The border takes the colour of the top-left pixel, which is normally background.
                Color corner = source.GetPixel(0, 0);
                int grey = (int)Math.Round(0.299 * corner.R + 0.587 * corner.G + 0.114 * corner.B);
                g.Clear(Color.FromArgb(grey, grey, grey));

                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                attributes.SetWrapMode(WrapMode.TileFlipXY);   // no fringe along the edges
                attributes.SetColorMatrix(Greyscale);
                g.DrawImage(source, new Rectangle(Padding, Padding, scaledW, scaledH),
                    0, 0, w, h, GraphicsUnit.Pixel, attributes);
            }
            return result;
        }

        sealed class Segment
        {
            public double Left, Top, Bottom;
            public string Text;
        }

        /// <summary>
        /// Turns the engine's result into plain text. Pieces that sit on the same visual row
        /// (table cells, columns of a form) are put back on one line, left to right.
        /// </summary>
        static string BuildText(OcrResult result, bool keepLineBreaks, bool spaceless)
        {
            var segments = new List<Segment>();
            foreach (OcrLine line in result.Lines)
            {
                Segment segment = ToSegment(line, spaceless);
                if (segment != null) segments.Add(segment);
            }
            segments.Sort((a, b) => a.Top.CompareTo(b.Top));

            var rows = new List<List<Segment>>();
            foreach (Segment segment in segments)
            {
                List<Segment> row = null;
                for (int i = rows.Count - 1; i >= 0 && i >= rows.Count - 3; i--)
                {
                    if (OnSameRow(rows[i][0], segment)) { row = rows[i]; break; }
                }
                if (row == null) { row = new List<Segment>(); rows.Add(row); }
                row.Add(segment);
            }

            string wordGap = spaceless ? "" : " ";
            var text = new StringBuilder();
            foreach (List<Segment> row in rows)
            {
                row.Sort((a, b) => a.Left.CompareTo(b.Left));
                if (text.Length > 0) text.Append(keepLineBreaks ? Environment.NewLine : wordGap);
                for (int i = 0; i < row.Count; i++)
                {
                    if (i > 0) text.Append(wordGap);
                    text.Append(row[i].Text);
                }
            }
            return text.ToString().Trim();
        }

        static Segment ToSegment(OcrLine line, bool spaceless)
        {
            if (line.Words.Count == 0) return null;

            var segment = new Segment();
            segment.Left = double.MaxValue;
            segment.Top = double.MaxValue;
            segment.Bottom = double.MinValue;

            var joined = new StringBuilder();
            foreach (OcrWord word in line.Words)
            {
                var box = word.BoundingRect;
                segment.Left = Math.Min(segment.Left, box.X);
                segment.Top = Math.Min(segment.Top, box.Y);
                segment.Bottom = Math.Max(segment.Bottom, box.Y + box.Height);
                joined.Append(word.Text);
            }

            // Chinese and Japanese are written without spaces between words.
            segment.Text = spaceless ? joined.ToString() : line.Text;
            return segment;
        }

        static bool OnSameRow(Segment a, Segment b)
        {
            double overlap = Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Top, b.Top);
            double smaller = Math.Min(a.Bottom - a.Top, b.Bottom - b.Top);
            return overlap > 0.5 * smaller;
        }

        static bool IsSpaceless(string languageTag)
        {
            return languageTag.StartsWith("zh", StringComparison.OrdinalIgnoreCase)
                || languageTag.StartsWith("ja", StringComparison.OrdinalIgnoreCase);
        }
    }
}
