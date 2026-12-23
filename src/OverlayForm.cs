using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace ScrapeText
{
    /// <summary>
    /// Covers every monitor with a dimmed, frozen screenshot and lets the user drag a box.
    /// Because the picture is frozen, menus and tooltips that were open stay capturable.
    /// </summary>
    sealed class OverlayForm : Form
    {
        const int MinSelection = 4;
        const int EscapeHotkeyId = 2;
        const string HintText = "Drag to select text   \u00B7   Esc to cancel";
        static readonly Color Accent = Color.FromArgb(56, 132, 255);

        readonly Rectangle screenBounds;   // all monitors together, in screen coordinates
        readonly Bitmap shot;
        readonly Bitmap dimmed;
        readonly Font labelFont = new Font("Segoe UI", 9f);
        readonly Rectangle hintRect;

        Point anchor;
        Rectangle selection;
        bool dragging;
        bool finished;

        public OverlayForm()
        {
            screenBounds = SystemInformation.VirtualScreen;

            shot = new Bitmap(screenBounds.Width, screenBounds.Height, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(shot))
                g.CopyFromScreen(screenBounds.Location, Point.Empty, screenBounds.Size);

            dimmed = shot.Clone(new Rectangle(Point.Empty, shot.Size), PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(dimmed))
            using (Brush shade = new SolidBrush(Color.FromArgb(115, 0, 0, 0)))
                g.FillRectangle(shade, 0, 0, dimmed.Width, dimmed.Height);

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = screenBounds;
            ShowInTaskbar = false;
            TopMost = true;
            Cursor = Cursors.Cross;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque, true);

            // The hint sits at the top of whichever monitor the mouse is on.
            Rectangle monitor = Screen.FromPoint(Cursor.Position).Bounds;
            Size textSize = TextRenderer.MeasureText(HintText, labelFont);
            Size pill = new Size(textSize.Width + 28, textSize.Height + 14);
            hintRect = new Rectangle(
                monitor.X - screenBounds.X + (monitor.Width - pill.Width) / 2,
                monitor.Y - screenBounds.Y + 24,
                pill.Width, pill.Height);
        }

        /// <summary>The selected area in screen coordinates.</summary>
        public Rectangle SelectionOnScreen
        {
            get
            {
                return new Rectangle(selection.X + screenBounds.X, selection.Y + screenBounds.Y,
                    selection.Width, selection.Height);
            }
        }

        /// <summary>A copy of the selected part of the screenshot. The caller disposes it.</summary>
        public Bitmap CropSelection()
        {
            return shot.Clone(selection, PixelFormat.Format24bppRgb);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Activate();
        }

        // Esc is also taken as a system-wide hotkey while the overlay is up. Windows does not
        // always let a background app take keyboard focus, and a full-screen overlay that
        // cannot be dismissed from the keyboard would be a trap.
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.RegisterHotKey(Handle, EscapeHotkeyId, 0, (uint)Keys.Escape);
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            Native.UnregisterHotKey(Handle, EscapeHotkeyId);
            base.OnHandleDestroyed(e);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_HOTKEY && m.WParam.ToInt32() == EscapeHotkeyId)
            {
                Finish(DialogResult.Cancel);
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Rectangle clip = e.ClipRectangle;

            g.CompositingMode = CompositingMode.SourceCopy;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.DrawImage(dimmed, clip, clip, GraphicsUnit.Pixel);

            if (selection.Width > 0 && selection.Height > 0)
            {
                Rectangle visible = Rectangle.Intersect(selection, clip);
                if (!visible.IsEmpty) g.DrawImage(shot, visible, visible, GraphicsUnit.Pixel);

                g.CompositingMode = CompositingMode.SourceOver;
                using (Pen border = new Pen(Accent))
                    g.DrawRectangle(border, selection.X - 1, selection.Y - 1, selection.Width + 1, selection.Height + 1);

                Rectangle label = LabelRect(selection);
                using (Brush back = new SolidBrush(Accent))
                    g.FillRectangle(back, label);
                TextRenderer.DrawText(g, SizeText(selection), labelFont, label, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
            else if (!dragging)
            {
                g.CompositingMode = CompositingMode.SourceOver;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath path = Pill(hintRect))
                using (Brush back = new SolidBrush(Color.FromArgb(24, 24, 24)))
                    g.FillPath(back, path);
                g.SmoothingMode = SmoothingMode.None;
                TextRenderer.DrawText(g, HintText, labelFont, hintRect, Color.White, Color.FromArgb(24, 24, 24),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right) { Finish(DialogResult.Cancel); return; }
            if (e.Button != MouseButtons.Left) return;

            dragging = true;
            anchor = e.Location;
            Invalidate(hintRect);
            SetSelection(Rectangle.Empty);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!dragging) return;

            Rectangle area = new Rectangle(Point.Empty, shot.Size);
            int x1 = Math.Max(area.Left, Math.Min(anchor.X, e.X));
            int y1 = Math.Max(area.Top, Math.Min(anchor.Y, e.Y));
            int x2 = Math.Min(area.Right, Math.Max(anchor.X, e.X));
            int y2 = Math.Min(area.Bottom, Math.Max(anchor.Y, e.Y));
            SetSelection(Rectangle.FromLTRB(x1, y1, x2, y2));
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || !dragging) return;
            dragging = false;

            if (selection.Width >= MinSelection && selection.Height >= MinSelection)
            {
                Finish(DialogResult.OK);
            }
            else
            {
                // A stray click: stay open so the user can try again.
                SetSelection(Rectangle.Empty);
                Invalidate(hintRect);
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) Finish(DialogResult.Cancel);
            base.OnKeyDown(e);
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            Finish(DialogResult.Cancel);   // Alt+Tab, Win key and so on
        }

        void Finish(DialogResult result)
        {
            if (finished) return;
            finished = true;
            DialogResult = result;
        }

        void SetSelection(Rectangle value)
        {
            if (value == selection) return;
            InvalidateSelection(selection);
            selection = value;
            InvalidateSelection(selection);
        }

        void InvalidateSelection(Rectangle area)
        {
            if (area.Width <= 0 || area.Height <= 0) return;
            Invalidate(Rectangle.Inflate(area, 2, 2));
            Invalidate(LabelRect(area));
        }

        static string SizeText(Rectangle area)
        {
            return area.Width + " \u00D7 " + area.Height;
        }

        /// <summary>Where the "width x height" tag goes: under the bottom-right corner, or inside if there is no room.</summary>
        Rectangle LabelRect(Rectangle area)
        {
            Size size = TextRenderer.MeasureText(SizeText(area), labelFont);
            size.Width += 10;
            size.Height += 4;

            int x = Math.Max(0, area.Right - size.Width);
            int y = area.Bottom + 6;
            if (y + size.Height > ClientSize.Height) y = area.Bottom - size.Height - 6;
            return new Rectangle(x, y, size.Width, size.Height);
        }

        static GraphicsPath Pill(Rectangle r)
        {
            int d = r.Height;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 90, 180);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 180);
            path.CloseFigure();
            return path;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                shot.Dispose();
                dimmed.Dispose();
                labelFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
