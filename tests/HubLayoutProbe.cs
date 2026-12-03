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
                        }
                        form.Close();
                    }
                }
            }
            Console.WriteLine("LAYOUT_CASES=" + cases + " FAILURES=" + failures);
            return failures == 0 ? 0 : 1;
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
