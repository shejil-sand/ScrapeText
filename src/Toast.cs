using System;
using System.Drawing;
using System.Windows.Forms;

namespace ScrapeText
{
    /// <summary>
    /// A small pop-up in the corner of the screen that shows what was copied.
    /// It never takes keyboard focus, and a click dismisses it.
    /// </summary>
    sealed class Toast : Form
    {
        const int MaxBodyLines = 4;
        const int MaxBodyChars = 400;

        static Toast current;

        readonly string title;
        readonly string body;
        readonly Color accent;
        readonly Font titleFont = new Font("Segoe UI Semibold", 10f);
        readonly Font bodyFont = new Font("Segoe UI", 9f);
        readonly Timer timer = new Timer();
        readonly Rectangle titleRect;
        readonly Rectangle bodyRect;
        readonly int barWidth;
        bool fading;

        const TextFormatFlags BodyFlags = TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl
            | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;

        /// <summary>Shows a toast on the given screen, replacing any toast already visible.</summary>
        public static void Display(string title, string body, bool isError, Screen screen)
        {
            Dismiss();
            current = new Toast(title, body, isError, screen);
            current.Show();
        }

        public static void Dismiss()
        {
            if (current != null) current.Close();
        }

        Toast(string title, string body, bool isError, Screen screen)
        {
            this.title = title;
            this.body = body.Length > MaxBodyChars ? body.Substring(0, MaxBodyChars) + "\u2026" : body;
            accent = isError ? Color.FromArgb(232, 72, 72) : Color.FromArgb(56, 132, 255);

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = Color.FromArgb(32, 32, 32);
            DoubleBuffered = true;

            float scale;
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96f;
            int pad = (int)(14 * scale);
            int width = (int)(360 * scale);
            barWidth = (int)(4 * scale);

            int textLeft = barWidth + pad;
            int textWidth = width - textLeft - pad;
            titleRect = new Rectangle(textLeft, pad, textWidth, titleFont.Height);

            int bodyHeight = 0;
            if (this.body.Length > 0)
            {
                Size measured = TextRenderer.MeasureText(this.body, bodyFont,
                    new Size(textWidth, int.MaxValue), BodyFlags);
                bodyHeight = Math.Min(measured.Height, bodyFont.Height * MaxBodyLines);
            }
            bodyRect = new Rectangle(textLeft, titleRect.Bottom + (int)(4 * scale), textWidth, bodyHeight);

            int height = (bodyHeight > 0 ? bodyRect.Bottom : titleRect.Bottom) + pad;
            Rectangle area = screen.WorkingArea;
            int margin = (int)(16 * scale);
            Bounds = new Rectangle(area.Right - width - margin, area.Bottom - height - margin, width, height);

            timer.Interval = isError ? 6000 : 2200;
            timer.Tick += OnTick;
            timer.Start();
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW | Native.WS_EX_TOPMOST;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int round = Native.DWMWCP_ROUND;   // rounded corners on Windows 11; ignored on older versions
            Native.DwmSetWindowAttribute(Handle, Native.DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            using (Brush bar = new SolidBrush(accent))
                e.Graphics.FillRectangle(bar, 0, 0, barWidth, ClientSize.Height);

            TextRenderer.DrawText(e.Graphics, title, titleFont, titleRect, Color.White,
                TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if (bodyRect.Height > 0)
                TextRenderer.DrawText(e.Graphics, body, bodyFont, bodyRect, Color.FromArgb(200, 200, 200), BodyFlags);
        }

        protected override void OnClick(EventArgs e)
        {
            Close();
        }

        void OnTick(object sender, EventArgs e)
        {
            if (!fading)
            {
                fading = true;
                timer.Interval = 30;
                return;
            }
            if (Opacity > 0.15) Opacity -= 0.12;
            else Close();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (current == this) current = null;
            base.OnFormClosed(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                timer.Dispose();
                titleFont.Dispose();
                bodyFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
