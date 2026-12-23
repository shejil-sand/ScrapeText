using System;
using System.Drawing;
using System.Windows.Forms;

namespace ScrapeText
{
    /// <summary>Asks the user to press a new key combination.</summary>
    sealed class HotkeyDialog : Form
    {
        readonly TextBox box = new TextBox();
        readonly Label hint = new Label();

        public uint Mods { get; private set; }
        public Keys Key { get; private set; }

        public HotkeyDialog(uint mods, Keys key)
        {
            Mods = mods;
            Key = key;

            SuspendLayout();
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = SystemFonts.MessageBoxFont;
            Text = "Change Hotkey";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(330, 138);

            Label prompt = new Label();
            prompt.Text = "Press the new key combination:";
            prompt.AutoSize = true;
            prompt.Location = new Point(12, 14);

            box.ReadOnly = true;
            box.TabStop = false;
            box.TextAlign = HorizontalAlignment.Center;
            box.BackColor = SystemColors.Window;
            box.Location = new Point(12, 40);
            box.Width = 306;
            box.Text = HotkeyText.Format(Mods, Key);

            hint.AutoSize = true;
            hint.ForeColor = SystemColors.GrayText;
            hint.Location = new Point(12, 70);
            hint.Text = "Enter to save, Esc to cancel";

            Button ok = new Button();
            ok.Text = "OK";
            ok.DialogResult = DialogResult.OK;
            ok.SetBounds(158, 100, 76, 27);

            Button cancel = new Button();
            cancel.Text = "Cancel";
            cancel.DialogResult = DialogResult.Cancel;
            cancel.SetBounds(242, 100, 76, 27);

            Controls.AddRange(new Control[] { prompt, box, hint, ok, cancel });
            ResumeLayout(false);
            PerformLayout();
        }

        // Every key press comes through here first, so the dialog sees combinations
        // (Ctrl+Tab, Alt+F1 and so on) before any control can react to them.
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            Keys code = keyData & Keys.KeyCode;
            Keys modifiers = keyData & Keys.Modifiers;

            if (modifiers == Keys.None && code == Keys.Escape) { DialogResult = DialogResult.Cancel; return true; }
            if (modifiers == Keys.None && code == Keys.Enter) { DialogResult = DialogResult.OK; return true; }

            // A modifier on its own: wait for the real key.
            if (code == Keys.ControlKey || code == Keys.ShiftKey || code == Keys.Menu
                || code == Keys.LWin || code == Keys.RWin)
                return true;

            bool functionKey = code >= Keys.F1 && code <= Keys.F24;
            bool hasCtrlOrAlt = (modifiers & (Keys.Control | Keys.Alt)) != 0;
            if (!functionKey && !hasCtrlOrAlt)
            {
                // A plain key or Shift+key would stop that key from typing anywhere else.
                hint.ForeColor = Color.Firebrick;
                hint.Text = "Include Ctrl or Alt, or use a function key";
                return true;
            }

            uint mods = 0;
            if ((modifiers & Keys.Control) != 0) mods |= Native.MOD_CONTROL;
            if ((modifiers & Keys.Alt) != 0) mods |= Native.MOD_ALT;
            if ((modifiers & Keys.Shift) != 0) mods |= Native.MOD_SHIFT;

            Mods = mods;
            Key = code;
            box.Text = HotkeyText.Format(Mods, Key);
            hint.ForeColor = SystemColors.GrayText;
            hint.Text = "Enter to save, Esc to cancel";
            return true;
        }
    }
}
