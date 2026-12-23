using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Windows.Globalization;

namespace ScrapeText
{
    /// <summary>The tray icon, its menu, the global hotkey, and the capture flow that ties them together.</summary>
    sealed class TrayApp : ApplicationContext
    {
        const int HotkeyId = 1;
        const int MaxHistory = 10;

        readonly Settings settings = Settings.Load();
        readonly List<string> history = new List<string>();   // newest first; kept in memory only
        readonly MessageWindow window = new MessageWindow();
        readonly NotifyIcon tray = new NotifyIcon();
        readonly ContextMenuStrip menu = new ContextMenuStrip();

        readonly ToolStripMenuItem captureItem = new ToolStripMenuItem("Capture Text from Area");
        readonly ToolStripMenuItem copyLastItem = new ToolStripMenuItem("Copy Last");
        readonly ToolStripMenuItem recentItem = new ToolStripMenuItem("Recent");
        readonly ToolStripMenuItem languageItem = new ToolStripMenuItem("OCR Language");
        readonly ToolStripMenuItem hotkeyItem = new ToolStripMenuItem("Change Hotkey...");
        readonly ToolStripMenuItem lineBreaksItem = new ToolStripMenuItem("Keep Line Breaks");
        readonly ToolStripMenuItem notifyItem = new ToolStripMenuItem("Show Notifications");
        readonly ToolStripMenuItem startupItem = new ToolStripMenuItem("Start with Windows");

        bool hotkeyRegistered;
        bool busy;

        public TrayApp(bool silent)
        {
            BuildMenu();

            using (Stream icon = typeof(TrayApp).Assembly.GetManifestResourceStream("app.ico"))
                tray.Icon = new Icon(icon, SystemInformation.SmallIconSize);
            tray.ContextMenuStrip = menu;
            tray.MouseClick += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) Capture(true);
            };
            tray.Visible = true;

            window.CaptureRequested += Capture;
            RegisterHotkey();

            string hotkey = HotkeyText.Format(settings.HotkeyMods, settings.HotkeyKey);
            if (!hotkeyRegistered)
                Toast.Display("Hotkey unavailable", hotkey + " is already used by another program. "
                    + "Close that program, or right-click the ScrapeText tray icon and choose Change Hotkey.",
                    true, Screen.PrimaryScreen);
            else if (!silent)
                Toast.Display("ScrapeText is running", "Press " + hotkey + " and drag a box around any text.",
                    false, Screen.PrimaryScreen);
        }

        // ---------------------------------------------------------------- capture

        /// <param name="settle">Wait a moment first so a closing menu is not part of the screenshot.</param>
        async void Capture(bool settle)
        {
            if (busy) return;
            busy = true;
            try
            {
                Toast.Dismiss();
                if (settle) await Task.Delay(250);

                Bitmap crop;
                Screen screen;
                using (OverlayForm overlay = new OverlayForm())
                {
                    if (overlay.ShowDialog() != DialogResult.OK) return;
                    crop = overlay.CropSelection();
                    screen = Screen.FromRectangle(overlay.SelectionOnScreen);
                }

                string text;
                using (crop)
                    text = await Ocr.RecognizeAsync(crop, settings.Language, settings.KeepLineBreaks);

                if (text.Length == 0)
                {
                    Toast.Display("No text found", "Nothing readable in the selected area.", true, screen);
                    return;
                }

                CopyToClipboard(text);
                Remember(text);
                if (settings.ShowNotifications) Toast.Display("Copied to clipboard", text, false, screen);
            }
            catch (Exception ex)
            {
                Toast.Display("Capture failed", ex.Message, true, Screen.PrimaryScreen);
            }
            finally
            {
                busy = false;
            }
        }

        static void CopyToClipboard(string text)
        {
            // Retries for a moment in case another program has the clipboard open.
            Clipboard.SetDataObject(text, true, 10, 50);
        }

        void Remember(string text)
        {
            history.Remove(text);
            history.Insert(0, text);
            if (history.Count > MaxHistory) history.RemoveAt(history.Count - 1);
        }

        void CopyFromHistory(string text)
        {
            try
            {
                CopyToClipboard(text);
                Remember(text);
                if (settings.ShowNotifications)
                    Toast.Display("Copied to clipboard", text, false, Screen.FromPoint(Cursor.Position));
            }
            catch (Exception ex)
            {
                Toast.Display("Copy failed", ex.Message, true, Screen.PrimaryScreen);
            }
        }

        // ---------------------------------------------------------------- hotkey

        void RegisterHotkey()
        {
            Native.UnregisterHotKey(window.Handle, HotkeyId);
            hotkeyRegistered = Native.RegisterHotKey(window.Handle, HotkeyId,
                settings.HotkeyMods | Native.MOD_NOREPEAT, (uint)settings.HotkeyKey);

            string hotkey = HotkeyText.Format(settings.HotkeyMods, settings.HotkeyKey);
            tray.Text = hotkeyRegistered ? "ScrapeText (" + hotkey + ")" : "ScrapeText (hotkey unavailable)";
        }

        void ChangeHotkey()
        {
            if (busy) return;
            busy = true;
            try
            {
                // Released while the dialog is open so the current combination can be pressed in it.
                Native.UnregisterHotKey(window.Handle, HotkeyId);

                uint oldMods = settings.HotkeyMods;
                Keys oldKey = settings.HotkeyKey;
                using (HotkeyDialog dialog = new HotkeyDialog(oldMods, oldKey))
                {
                    if (dialog.ShowDialog() == DialogResult.OK)
                    {
                        settings.HotkeyMods = dialog.Mods;
                        settings.HotkeyKey = dialog.Key;
                    }
                }

                RegisterHotkey();
                if (hotkeyRegistered)
                {
                    settings.Save();
                }
                else if (settings.HotkeyMods != oldMods || settings.HotkeyKey != oldKey)
                {
                    MessageBox.Show(HotkeyText.Format(settings.HotkeyMods, settings.HotkeyKey)
                        + " is already used by another program. The previous hotkey was kept.",
                        "ScrapeText", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    settings.HotkeyMods = oldMods;
                    settings.HotkeyKey = oldKey;
                    RegisterHotkey();
                }
            }
            finally
            {
                busy = false;
            }
        }

        // ---------------------------------------------------------------- menu

        void BuildMenu()
        {
            captureItem.Font = new Font(captureItem.Font, FontStyle.Bold);
            captureItem.Click += delegate { Capture(true); };

            copyLastItem.Click += delegate { if (history.Count > 0) CopyFromHistory(history[0]); };
            hotkeyItem.Click += delegate { ChangeHotkey(); };

            lineBreaksItem.Click += delegate
            {
                settings.KeepLineBreaks = !settings.KeepLineBreaks;
                settings.Save();
            };
            notifyItem.Click += delegate
            {
                settings.ShowNotifications = !settings.ShowNotifications;
                settings.Save();
            };
            startupItem.Click += delegate
            {
                try { Startup.SetEnabled(!Startup.IsEnabled()); }
                catch (Exception ex) { Toast.Display("Could not change startup", ex.Message, true, Screen.PrimaryScreen); }
            };

            ToolStripMenuItem exitItem = new ToolStripMenuItem("Exit");
            exitItem.Click += delegate { ExitThread(); };

            menu.Items.AddRange(new ToolStripItem[]
            {
                captureItem, copyLastItem, recentItem,
                new ToolStripSeparator(),
                languageItem, hotkeyItem, lineBreaksItem, notifyItem, startupItem,
                new ToolStripSeparator(),
                exitItem
            });
            menu.Opening += delegate { RefreshMenu(); };
            RefreshMenu();
        }

        void RefreshMenu()
        {
            string hotkey = HotkeyText.Format(settings.HotkeyMods, settings.HotkeyKey);
            captureItem.ShortcutKeyDisplayString = hotkeyRegistered ? hotkey : null;
            hotkeyItem.Text = "Change Hotkey... (" + hotkey + ")";

            copyLastItem.Enabled = history.Count > 0;
            copyLastItem.Text = history.Count > 0 ? "Copy Last: \"" + Preview(history[0], 32) + "\"" : "Copy Last";

            recentItem.Enabled = history.Count > 0;
            recentItem.DropDownItems.Clear();
            foreach (string entry in history)
            {
                string text = entry;
                recentItem.DropDownItems.Add(Preview(text, 60), null, delegate { CopyFromHistory(text); });
            }
            if (history.Count > 0)
            {
                recentItem.DropDownItems.Add(new ToolStripSeparator());
                recentItem.DropDownItems.Add("Clear", null, delegate { history.Clear(); });
            }

            RefreshLanguages();

            lineBreaksItem.Checked = settings.KeepLineBreaks;
            notifyItem.Checked = settings.ShowNotifications;
            try { startupItem.Checked = Startup.IsEnabled(); }
            catch (Exception) { startupItem.Checked = false; }
        }

        void RefreshLanguages()
        {
            languageItem.DropDownItems.Clear();

            ToolStripMenuItem auto = new ToolStripMenuItem("Automatic (Windows languages)");
            auto.Checked = settings.Language.Length == 0;
            auto.Click += delegate { SetLanguage(""); };
            languageItem.DropDownItems.Add(auto);

            try
            {
                foreach (Language language in Ocr.AvailableLanguages())
                {
                    string tag = language.LanguageTag;
                    ToolStripMenuItem item = new ToolStripMenuItem(language.DisplayName);
                    item.Checked = string.Equals(tag, settings.Language, StringComparison.OrdinalIgnoreCase);
                    item.Click += delegate { SetLanguage(tag); };
                    languageItem.DropDownItems.Add(item);
                }
            }
            catch (Exception) { }   // the list is a convenience; capture reports real OCR problems

            languageItem.DropDownItems.Add(new ToolStripSeparator());
            languageItem.DropDownItems.Add("Add Languages...", null, delegate
            {
                // Each Windows language pack can include an "Optical character recognition" feature.
                try { Process.Start("ms-settings:regionlanguage"); }
                catch (Exception) { }
            });
        }

        void SetLanguage(string tag)
        {
            settings.Language = tag;
            settings.Save();
        }

        /// <summary>One line of text, shortened, safe to use as a menu caption.</summary>
        static string Preview(string text, int maxLength)
        {
            var sb = new StringBuilder();
            bool pendingSpace = false;
            foreach (char c in text)
            {
                if (char.IsWhiteSpace(c)) { pendingSpace = sb.Length > 0; continue; }
                if (pendingSpace) { sb.Append(' '); pendingSpace = false; }
                sb.Append(c);
                if (sb.Length >= maxLength) { sb.Append('\u2026'); break; }
            }
            return sb.ToString().Replace("&", "&&");
        }

        // ---------------------------------------------------------------- shutdown

        protected override void ExitThreadCore()
        {
            Native.UnregisterHotKey(window.Handle, HotkeyId);
            tray.Visible = false;
            base.ExitThreadCore();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                tray.Dispose();
                menu.Dispose();
                window.DestroyHandle();
            }
            base.Dispose(disposing);
        }

        /// <summary>A hidden window that receives the hotkey and "capture now" requests.</summary>
        sealed class MessageWindow : NativeWindow
        {
            /// <summary>The argument says whether to wait briefly before taking the screenshot.</summary>
            public event Action<bool> CaptureRequested;

            public MessageWindow()
            {
                CreateHandle(new CreateParams());
            }

            protected override void WndProc(ref Message m)
            {
                bool fromHotkey = m.Msg == Native.WM_HOTKEY;
                if (fromHotkey || m.Msg == Program.CaptureMessage)
                {
                    Action<bool> handler = CaptureRequested;
                    if (handler != null) handler(!fromHotkey);
                    return;
                }
                base.WndProc(ref m);
            }
        }
    }
}
