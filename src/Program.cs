using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

[assembly: AssemblyTitle("ScrapeText")]
[assembly: AssemblyProduct("ScrapeText")]
[assembly: AssemblyDescription("Select an area of the screen and copy its text")]
[assembly: AssemblyVersion("1.0.0.0")]

namespace ScrapeText
{
    static class Program
    {
        /// <summary>Broadcast by a second instance to ask the running one to start a capture.</summary>
        public static readonly int CaptureMessage = Native.RegisterWindowMessage("ScrapeText.Capture");

        [STAThread]
        static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // ScrapeText.exe --file <image> [output.txt]
            // Reads the text in an image file. Without an output file the text goes to the clipboard.
            if (args.Length >= 2 && args[0] == "--file")
                return RunOnFile(args[1], args.Length >= 3 ? args[2] : null);

            bool silent = Array.IndexOf(args, "--silent") >= 0;

            bool firstInstance;
            using (new Mutex(true, "ScrapeText.SingleInstance", out firstInstance))
            {
                if (!firstInstance)
                {
                    // Already running in the tray: launching the exe again starts a capture.
                    // This process was started by the user, so it may hand over the right to
                    // come to the front; the running instance needs that for its overlay.
                    Native.AllowSetForegroundWindow(Native.ASFW_ANY);
                    Native.PostMessage(Native.HWND_BROADCAST, CaptureMessage, IntPtr.Zero, IntPtr.Zero);
                    return 0;
                }
                Application.Run(new TrayApp(silent));
            }
            return 0;
        }

        static int RunOnFile(string imagePath, string outputPath)
        {
            try
            {
                Settings settings = Settings.Load();
                string text;
                using (Bitmap image = new Bitmap(imagePath))
                {
                    text = Task.Run(() => Ocr.RecognizeAsync(image, settings.Language, settings.KeepLineBreaks)).Result;
                }

                if (outputPath != null) File.WriteAllText(outputPath, text, new UTF8Encoding(false));
                else if (text.Length > 0) Clipboard.SetDataObject(text, true, 10, 50);
                return 0;
            }
            catch (Exception ex)
            {
                Exception inner = ex is AggregateException && ex.InnerException != null ? ex.InnerException : ex;
                Console.Error.WriteLine(inner.Message);
                return 1;
            }
        }
    }
}
