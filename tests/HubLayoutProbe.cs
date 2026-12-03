using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace NillyHub
{
    internal static class HubLayoutProbe
    {
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;

        [STAThread]
        private static int Main(string[] args)
        {
            try { Native.SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string previews = args.Length > 0 ? args[0] : null;
            bool baseline = args.Length > 1 && args[1] == "baseline";
            if (previews != null) Directory.CreateDirectory(previews);
            int systemDpi;
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) systemDpi = (int)Math.Round(g.DpiX);
            int failures = 0;
            int cases = 0;
            int dialogCases = 0;
            int tileCases = 0;
            foreach (int dpi in baseline ? new[] { 96 } : new[] { 96, 120, 144, 192 })
            {
                ConstructorInfo scaled = typeof(MainForm).GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    null, new[] { typeof(bool), typeof(int) }, null);
                using (MainForm form = scaled == null ? new MainForm(true) : (MainForm)scaled.Invoke(new object[] { true, dpi }))
                {
                    float scale = dpi / 96f;
                    form.StartPosition = FormStartPosition.Manual;
                    form.Location = new Point(12, 12);
                    form.ShowInTaskbar = false;
                    SetField(form, "_dark", true);
                    form.ApplyTheme();
                    Control header = Field<Control>(form, "_header");
                    Control footer = Field<Control>(form, "_footer");
                    ScrollableControl cards = Field<ScrollableControl>(form, "_grid");
                    using (ScaledFonts fonts = new ScaledFonts())
                    {
                        if (dpi != systemDpi) fonts.Apply(form, (float)dpi / systemDpi);
                        form.Show();
                        TextBox search = Field<TextBox>(form, "_txtSearch");
                        Native.SetCueBanner(search, "Αναζήτηση… (Ctrl+F)");
                        Application.DoEvents();
                        foreach (bool update in new[] { false, true })
                        {
                            ApplyUpdate(form, update);
                            foreach (int width in new[] { 444, 500, 575, 585, 610, 645, 760, 930, 1160, 585 })
                            {
                                form.ClientSize = new Size((int)Math.Round(width * scale), (int)Math.Round(430 * scale));
                                Application.DoEvents();
                                string caseName = dpi + "dpi / " + width + "px / update=" + update;
                                failures += CheckGroup(header, "header", caseName);
                                failures += CheckGroup(footer, "footer", caseName);
                                if (Field<Control>(form, "_lblStatus").Width < (int)Math.Round(126 * scale))
                                    failures += Fail(caseName, "status has no readable space");
                                if (cards.HorizontalScroll.Visible)
                                    failures += Fail(caseName, "horizontal card scrollbar");
                                if (Field<Control>(form, "_btnHubUpd").Visible != update)
                                    failures += Fail(caseName, "Hub update button state");
                                if (previews != null && dpi == systemDpi && (width == 444 || width == 760 || width == 1160))
                                    Capture(form, Path.Combine(previews, "hub-" + width + (update ? "-update" : "") + ".png"));
                                cases++;
                            }
                        }
                        if (!baseline)
                        {
                            form.ClientSize = new Size((int)Math.Round(444 * scale), (int)Math.Round(430 * scale));
                            Application.DoEvents();
                            AkButton overflow = Field<AkButton>(form, "_btnMore");
                            if (!overflow.Visible || Field<AkButton>(form, "_btnSuiteAll").Visible || Field<AkButton>(form, "_btnWinSwap").Visible)
                                failures += Fail(dpi + "dpi", "compact action visibility");
                            else
                            {
                                overflow.Focus();
                                overflow.PerformClick();
                                Application.DoEvents();
                                ContextMenuStrip popup = Field<ContextMenuStrip>(form, "_moreMenu");
                                if (popup == null || !popup.Visible || popup.Items.Count < 2)
                                    failures += Fail(dpi + "dpi", "overflow action access");
                                else
                                {
                                    if (previews != null && dpi == systemDpi)
                                        Capture(popup, Path.Combine(previews, "hub-menu.png"));
                                    popup.Close();
                                    Application.DoEvents();
                                    if (!overflow.Focused) failures += Fail(dpi + "dpi", "focus did not return to the menu button");
                                }
                            }
                            SquareAppTile first = null;
                            foreach (Control item in cards.Controls)
                                if (item.Visible && item is SquareAppTile) { first = (SquareAppTile)item; break; }
                            if (first == null) failures += Fail(dpi + "dpi", "no first card to test the scrollbar gutter");
                            else
                            {
                                int left = first.Left;
                                search.Text = first.App.DisplayName;
                                Application.DoEvents();
                                if (!first.Visible || cards.HorizontalScroll.Visible || Math.Abs(first.Left - left) > 1)
                                    failures += Fail(dpi + "dpi", "filtered columns shift or overflow");
                                search.Text = "no-matching-layout-probe-app";
                                Application.DoEvents();
                                Label empty = Field<Label>(form, "_emptyGrid");
                                if (empty == null || !empty.Visible || first.Visible || cards.HorizontalScroll.Visible)
                                    failures += Fail(dpi + "dpi", "empty search result not displayed cleanly");
                                else if (previews != null && dpi == systemDpi)
                                    Capture(form, Path.Combine(previews, "hub-empty.png"));
                                search.Clear();
                                Application.DoEvents();
                                if (!first.Visible || empty == null || empty.Visible)
                                    failures += Fail(dpi + "dpi", "clearing search did not restore the cards");
                            }
                            failures += CheckDialogs(form, search, dpi, systemDpi, previews, ref dialogCases);
                            failures += CheckTile(form, dpi, ref tileCases);
                            failures += CheckSharedButton(form, dpi);
                        }
                        form.Close();
                    }
                }
            }
            Console.WriteLine("LAYOUT_CASES=" + cases + " DIALOG_CASES=" + dialogCases + " TILE_CASES=" + tileCases + " FAILURES=" + failures);
            return failures == 0 ? 0 : 1;
        }

        private static int CheckSharedButton(Form owner, int dpi)
        {
            string scenario = "shared button / " + dpi + "dpi";
            using (Form host = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.CenterParent })
            using (AkButton button = new AkButton { Icon = AkIcon.Refresh, Size = new Size(100, 34), VisualScale = dpi / 96f })
            {
                host.ClientSize = button.Size;
                host.Controls.Add(button);
                host.Show(owner);
                Application.DoEvents();
                if (button.HintText() != "Ανανέωση" || button.AccessibleName != "Ανανέωση")
                    return Fail(scenario, "icon-only control has no tooltip or accessible name");
                Color rest = ButtonFill(button);
                Type type = typeof(AkButton);
                type.GetMethod("OnMouseEnter", Fields).Invoke(button, new object[] { EventArgs.Empty });
                Color hover = ButtonFill(button);
                type.GetMethod("OnMouseDown", Fields).Invoke(button, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 5, 5, 0) });
                Color down = ButtonFill(button);
                button.Enabled = false;
                Color disabled = ButtonFill(button);
                if (rest == hover || hover == down || down == disabled || rest == disabled)
                    return Fail(scenario, "button paint did not distinguish rest, hover, pressed and disabled");
                button.Text = "Πλήρης περιγραφή μιας πολύ μεγάλης ενέργειας";
                if (button.HintText() != button.Text)
                    return Fail(scenario, "clipped caption not available in a tooltip");
            }
            return 0;
        }

        private static Color ButtonFill(Control button)
        {
            using (Bitmap image = new Bitmap(button.Width, button.Height))
            {
                button.DrawToBitmap(image, new Rectangle(0, 0, image.Width, image.Height));
                return image.GetPixel(10, image.Height / 2);
            }
        }

        private static int CheckTile(Form owner, int dpi, ref int cases)
        {
            int errors = 0;
            SuiteApp app = new SuiteApp
            {
                Id = "layout-test-tile", RepoName = "layout-test-tile",
                DisplayName = "Nilly Example with a long app name that will not fit the card",
                ShortTag = "Έλεγχος διάταξης", LocalVersion = "v2026.123.4567", RemoteVersion = "v2027.123.9876",
                AccentColor = Color.FromArgb(252, 150, 31)
            };
            using (ToolTip tip = new ToolTip())
            using (Form host = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.CenterParent })
            using (SquareAppTile tile = new SquareAppTile(app, tip, dpi / 96f))
            {
                host.ClientSize = tile.Size;
                host.Controls.Add(tile);
                host.Show(owner);
                int[] hits = new int[5];
                tile.LaunchClicked += delegate { hits[0]++; };
                tile.UpdateClicked += delegate { hits[1]++; };
                tile.FolderClicked += delegate { hits[2]++; };
                tile.SiteClicked += delegate { hits[3]++; };
                tile.InfoClicked += delegate { hits[4]++; };
                Rectangle[] actions = (Rectangle[])typeof(SquareAppTile).GetField("_btnRects", Fields).GetValue(tile);
                MethodInfo mouseMove = typeof(SquareAppTile).GetMethod("OnMouseMove", Fields);
                MethodInfo mouseClick = typeof(SquareAppTile).GetMethod("OnMouseClick", Fields);
                MethodInfo key = typeof(SquareAppTile).GetMethod("ProcessCmdKey", Fields);
                foreach (string state in new[] { "installed", "busy", "download", "offline" })
                {
                    app.IsInstalled = state == "installed" || state == "busy";
                    app.HasUpdate = app.IsInstalled;
                    app.FoundOnGitHub = state != "offline";
                    app.Busy = state == "busy";
                    tile.RefreshTile(true);
                    Array.Clear(hits, 0, hits.Length);
                    string scenario = "tile / " + dpi + "dpi / " + state;
                    string fullText = tip.GetToolTip(tile);
                    if (!fullText.Contains(app.DisplayName) || !fullText.Contains(app.RemoteVersion) ||
                        (app.IsInstalled && !fullText.Contains(app.LocalVersion)) ||
                        !tile.AccessibleDescription.Contains(app.RemoteVersion) || !tile.AccessibleDescription.Contains("Shift+F10"))
                        errors += Fail(scenario, "full name or version not available");

                    for (int i = 0; i < actions.Length; i++)
                    {
                        Rectangle b = actions[i];
                        mouseMove.Invoke(tile, new object[] { new MouseEventArgs(MouseButtons.None, 0, b.Left + b.Width / 2, b.Top + 1, 0) });
                        bool enabled = i >= 3 || state == "installed" || (state == "download" && i == 0);
                        if ((tile.Cursor == Cursors.Hand) != enabled)
                            errors += Fail(scenario, "cursor disagrees with action " + i);
                        mouseClick.Invoke(tile, new object[] { new MouseEventArgs(MouseButtons.Left, 1, b.Left + b.Width / 2, b.Top + 1, 0) });
                    }
                    for (int i = 0; i < hits.Length; i++)
                    {
                        int expected = i >= 3 || state == "installed" || (state == "download" && i == 1) ? 1 : 0;
                        if (hits[i] != expected) errors += Fail(scenario, "unexpected click count for action " + i);
                    }

                    mouseClick.Invoke(tile, new object[] { new MouseEventArgs(MouseButtons.Left, 1, actions[0].Right, actions[0].Top + 1, 0) });
                    if (hits[0] != (state == "installed" ? 1 : 0))
                        errors += Fail(scenario, "gap between icons launched the app");
                    key.Invoke(tile, new object[] { new Message(), Keys.Enter });
                    if (hits[0] != (state == "installed" ? 2 : 0) || hits[1] != (state == "installed" ? 1 : state == "download" ? 2 : 0))
                        errors += Fail(scenario, "Enter did not match the primary action");
                    cases++;
                }
            }
            return errors;
        }

        private static int CheckDialogs(MainForm owner, Control opener, int dpi, int systemDpi, string previews, ref int cases)
        {
            int failures = 0;
            float scale = dpi / 96f;
            string suiteRoot = SuiteCatalog.DetectSuiteRoot();
            SuiteApp example = SuiteCatalog.BuildBundledCatalog().Find(a => a.Id == "nillyuninstall");
            example.HasUpdate = true;
            example.LocalVersion = "v26.12.345";
            example.RemoteVersion = "v27.10.999";
            foreach (bool dark in new[] { true, false })
            {
                example.IsInstalled = dark; // Exercise both the longer install action and the open action.
                foreach (Size work in new[] { new Size(800, 640), new Size(500, 300), new Size(344, 225) })
                {
                    // This is a dialog-only test: callbacks never install software or launch Settings.
                    using (HubModalDialog compare = new AppCompareDialog(example, suiteRoot, dark, scale, null, null))
                    using (HubModalDialog windows = new WindowsSwitchDialog(dark, suiteRoot, scale))
                    using (SuiteInstallDialog install = new SuiteInstallDialog(dark, scale, "1,24 MB", 19))
                    using (SuiteInstallDialog current = new SuiteInstallDialog(dark, scale, "1,24 MB", 0))
                    {
                        foreach (HubModalDialog dialog in new[] { compare, windows, install, current })
                        {
                            string id = dialog == compare ? "compare" : dialog == windows ? "windows" : dialog == install ? "suite" : "suite-current";
                            string scenario = id + " / " + dpi + "dpi / " + work.Width + "x" + work.Height + " / dark=" + dark;
                            string preview = previews != null && dpi == systemDpi && dark && dialog != current ?
                                Path.Combine(previews, id + "-" + work.Width + ".png") : null;
                            using (ScaledFonts fonts = new ScaledFonts())
                            {
                                if (dpi != systemDpi) fonts.Apply(dialog, (float)dpi / systemDpi);
                                Size scaledWork = new Size((int)Math.Round(work.Width * scale), (int)Math.Round(work.Height * scale));
                                failures += CheckModal(owner, opener, dialog, scaledWork, scenario, preview,
                                    work.Width == 344 ? (int)Math.Round(104 * scale) : 0,
                                    dialog == install && work.Width == 800);
                            }
                            cases++;
                        }
                    }
                }
            }
            return failures;
        }

        private static int CheckModal(Form owner, Control opener, HubModalDialog dialog, Size work, string scenario,
            string preview, int minScrollableHeight, bool confirm)
        {
            int errors = 0;
            opener.Focus();
            dialog.Shown += delegate
            {
                dialog.BeginInvoke((Action)delegate
                {
                    try
                    {
                        dialog.FitToWorkArea(work);
                        Panel viewport = (Panel)dialog.Controls["dialogViewport"];
                        Panel body = (Panel)viewport.Controls["dialogBody"];
                        Panel footer = (Panel)dialog.Controls["dialogFooter"];
                        errors += CheckGroup(dialog, "dialog", scenario);
                        errors += CheckTextBounds(body, scenario);
                        errors += CheckTextBounds(footer, scenario);
                        if (dialog.Width > work.Width || dialog.Height > work.Height || viewport.ClientSize.Height <= 0 ||
                            viewport.HorizontalScroll.Visible || body.Width > viewport.ClientSize.Width)
                            errors += Fail(scenario, "dialog or scrollable body exceeds work area");
                        if (!((Control)dialog.CancelButton).Focused)
                            errors += Fail(scenario, "initial focus is not on Close/Cancel");
                        if (dialog is SuiteInstallDialog)
                        {
                            SuiteInstallDialog suite = (SuiteInstallDialog)dialog;
                            bool expectInstall = !scenario.StartsWith("suite-current", StringComparison.Ordinal);
                            if (!suite.OpenWindowsSettings || suite.InstallSuite != expectInstall)
                                errors += Fail(scenario, "suite option defaults changed");
                        }
                        if (minScrollableHeight > 0 && (!viewport.VerticalScroll.Visible || viewport.ClientSize.Height < minScrollableHeight))
                            errors += Fail(scenario, "short viewport needs vertical scrolling and enough room to read (" +
                                viewport.ClientSize.Height + "px available, " + minScrollableHeight + "px expected)");
                        if (preview != null) Capture(dialog, preview);
                        if (viewport.VerticalScroll.Visible)
                        {
                            Rectangle pinned = footer.Bounds;
                            MethodInfo key = typeof(HubModalDialog).GetMethod("ProcessCmdKey", Fields);
                            key.Invoke(dialog, new object[] { new Message(), Keys.PageDown });
                            if (viewport.AutoScrollPosition.Y >= 0 || footer.Bounds != pinned)
                                errors += Fail(scenario, "Page Down did not scroll the body independently");
                            if (preview != null) Capture(dialog, Path.ChangeExtension(preview, ".scrolled.png"));
                            key.Invoke(dialog, new object[] { new Message(), Keys.PageUp });
                            if (viewport.AutoScrollPosition.Y != 0)
                                errors += Fail(scenario, "Page Up did not return to top");
                        }
                        if (confirm) dialog.AcceptButton.PerformClick();
                        else typeof(Form).GetMethod("ProcessDialogKey", Fields).Invoke(dialog, new object[] { Keys.Escape });
                    }
                    catch (Exception ex) { errors += Fail(scenario, ex.ToString()); }
                    if (dialog.DialogResult == DialogResult.None)
                    {
                        errors += Fail(scenario, "dialog did not respond to confirm or Escape");
                        dialog.DialogResult = DialogResult.Cancel;
                    }
                });
            };
            if (dialog.ShowDialog(owner) != (confirm ? DialogResult.OK : DialogResult.Cancel))
                errors += Fail(scenario, "unexpected modal result");
            Application.DoEvents();
            if (!opener.Focused) errors += Fail(scenario, "focus did not return to the opener");
            return errors;
        }

        private static int CheckTextBounds(Control parent, string scenario)
        {
            int errors = CheckGroup(parent, parent.Name.Length > 0 ? parent.Name : parent.GetType().Name, scenario);
            foreach (Control child in parent.Controls)
            {
                if (!child.Visible) continue;
                if ((child is Label || child is ButtonBase) && child.Text.Length != 0)
                {
                    int inset = 0;
                    if (child is CheckBox) inset = Math.Max(14, (int)Math.Round(child.Font.Height * 1.4));
                    else if (child is Button) inset = Math.Max(12, child.Font.Height);
                    Size text = TextRenderer.MeasureText(child.Text, child.Font,
                        new Size(Math.Max(1, child.Width - child.Padding.Horizontal - inset), int.MaxValue),
                        TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix);
                    if (text.Height > child.Height - child.Padding.Vertical)
                        errors += Fail(scenario, "wrapped text is too tall: " + Display(child));
                }
                if (child.HasChildren) errors += CheckTextBounds(child, scenario);
            }
            return errors;
        }

        private static void ApplyUpdate(MainForm form, bool visible)
        {
            Dictionary<string, PublicRelease> versions = new Dictionary<string, PublicRelease>();
            versions["nillyhub"] = new PublicRelease { Tag = visible ? "v2.12.345" : "v1.6.23" };
            typeof(MainForm).GetMethod("ApplyPublicReleases", Fields).Invoke(form, new object[] { versions });
            Field<Label>(form, "_lblStatus").Text = visible ? "19 εφαρμογές · 12 διαθέσιμες ενημερώσεις" : "19 εφαρμογές";
            Application.DoEvents();
        }

        private static T Field<T>(MainForm form, string name)
        {
            return (T)typeof(MainForm).GetField(name, Fields).GetValue(form);
        }

        private static void SetField(MainForm form, string name, object value)
        {
            typeof(MainForm).GetField(name, Fields).SetValue(form, value);
        }

        private static int Fail(string scenario, string message)
        {
            Console.WriteLine("FAIL [" + scenario + "] " + message);
            return 1;
        }

        private static int CheckGroup(Control group, string area, string scenario)
        {
            int errors = 0;
            List<Control> visible = new List<Control>();
            foreach (Control child in group.Controls)
            {
                if (!child.Visible) continue;
                if (child.Width <= 0 || child.Height <= 0 || !group.ClientRectangle.Contains(child.Bounds))
                    errors += Fail(scenario, area + ": clipped " + Display(child));
                foreach (Control other in visible)
                    if (child.Bounds.IntersectsWith(other.Bounds))
                        errors += Fail(scenario, area + ": " + Display(child) + " overlaps " + Display(other));
                visible.Add(child);
            }
            return errors;
        }

        private static string Display(Control child)
        {
            return child.AccessibleName ?? (child.Text.Length == 0 ? child.GetType().Name : child.Text);
        }

        private static void Capture(Control control, string path)
        {
            using (Bitmap shot = new Bitmap(control.Width, control.Height))
            {
                control.DrawToBitmap(shot, new Rectangle(0, 0, control.Width, control.Height));
                shot.Save(path, ImageFormat.Png);
            }
        }

        private sealed class ScaledFonts : IDisposable
        {
            private readonly Dictionary<Font, Font> _fonts = new Dictionary<Font, Font>();

            public void Apply(Control container, float scale)
            {
                foreach (Control child in container.Controls)
                {
                    Font scaled;
                    if (!_fonts.TryGetValue(child.Font, out scaled))
                    {
                        scaled = new Font(child.Font.FontFamily, child.Font.Size * scale, child.Font.Style, child.Font.Unit);
                        _fonts.Add(child.Font, scaled);
                    }
                    child.Font = scaled;
                    Apply(child, scale);
                }
            }

            public void Dispose()
            {
                foreach (Font font in _fonts.Values) font.Dispose();
            }
        }
    }
}
