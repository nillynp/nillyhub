// ============================================================================
// NillyHub v1.2 — Ultra-Light Minimal Nilly Suite Launcher & Live GitHub Updater
// created by Nilly graphics (Nillygraphics · Sotiris Christos) — https://nillygraphics.com/
// Strictly C# 5 compatible (.NET Framework 4.x csc.exe — 0 external DLLs)
// ~58 KB Native EXE · 0 MB background RAM · ETag Cache · Zero-Flicker Grid
// ============================================================================

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Cache;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("NillyHub")]
[assembly: AssemblyDescription("Ultra-Light Minimal Nilly Suite Launcher & Live GitHub Auto-Updater — created by Nilly graphics (Nillygraphics · Sotiris Christos)")]
[assembly: AssemblyCompany("Nilly graphics (Nillygraphics · Sotiris Christos) — https://nillygraphics.com/")]
[assembly: AssemblyProduct("NillyHub")]
[assembly: AssemblyCopyright("Copyright (c) 2026 Nilly graphics (Sotiris Christos) — https://nillygraphics.com/")]
[assembly: AssemblyTrademark("Nilly graphics / Nillygraphics — Sotiris Christos")]
[assembly: AssemblyVersion("1.6.31.0")]
[assembly: AssemblyFileVersion("1.6.31.0")]

namespace NillyHub
{
    internal static class Native
    {
        public const int SW_RESTORE = 9;
        private const int EM_SETCUEBANNER = 0x1501;
        private const int WM_SETICON = 0x0080;
        private const int ICON_SMALL = 0;
        private const int ICON_BIG = 1;
        private const int GCLP_HICON = -14;
        private const int GCLP_HICONSM = -34;
        private const uint IMAGE_ICON = 1;
        private const int SHCNE_ASSOCCHANGED = 0x08000000;

        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int sz);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] private static extern int SetWindowTheme(IntPtr hWnd, string app, string id);
        [DllImport("kernel32.dll")] private static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string lpModuleName);
        [DllImport("kernel32.dll")] private static extern bool SetProcessWorkingSetSize(IntPtr hProcess, IntPtr minSize, IntPtr maxSize);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);
        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr LoadImage(IntPtr hInst, IntPtr name, uint type, int cx, int cy, uint fuLoad);
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr hIcon);
        [DllImport("user32.dll", EntryPoint = "SetClassLong")]
        private static extern IntPtr SetClassLong32(IntPtr hWnd, int nIndex, IntPtr dwNewLong);
        [DllImport("user32.dll", EntryPoint = "SetClassLongPtr")]
        private static extern IntPtr SetClassLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SetCurrentProcessExplicitAppUserModelID(string appId);
        [DllImport("shell32.dll")]
        private static extern void SHChangeNotify(int wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);

        [StructLayout(LayoutKind.Sequential)]
        private struct PropertyKey
        {
            public Guid FmtId;
            public uint Pid;
            public PropertyKey(Guid fmtId, uint pid) { FmtId = fmtId; Pid = pid; }
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct PropVariant
        {
            [FieldOffset(0)] public ushort Vt;
            [FieldOffset(8)] public IntPtr Ptr;
        }

        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPropertyStore
        {
            int GetCount(out uint cProps);
            int GetAt(uint iProp, out PropertyKey pkey);
            int GetValue(ref PropertyKey key, out PropVariant pv);
            int SetValue(ref PropertyKey key, ref PropVariant pv);
            int Commit();
        }

        [DllImport("shell32.dll")]
        private static extern int SHGetPropertyStoreForWindow(IntPtr hwnd, ref Guid riid, out IPropertyStore ppv);
        [DllImport("ole32.dll")]
        private static extern int PropVariantClear(ref PropVariant pvar);

        private static IntPtr SetClassIcon(IntPtr hwnd, int index, IntPtr hIcon)
        {
            return IntPtr.Size == 8 ? SetClassLongPtr64(hwnd, index, hIcon) : SetClassLong32(hwnd, index, hIcon);
        }

        public static void SetAppUserModelId(string appId)
        {
            try { SetCurrentProcessExplicitAppUserModelID(appId); } catch { }
        }

        public static void NotifyShellIconsChanged()
        {
            try { SHChangeNotify(SHCNE_ASSOCCHANGED, 0, IntPtr.Zero, IntPtr.Zero); } catch { }
        }

        private static void SetWindowStringProp(IPropertyStore store, PropertyKey key, string value)
        {
            PropVariant pv = new PropVariant { Vt = 31, Ptr = Marshal.StringToCoTaskMemUni(value) };
            try { store.SetValue(ref key, ref pv); }
            finally { PropVariantClear(ref pv); }
        }

        public static void ApplyWindowTaskbarIdentity(IntPtr hwnd, string appId, string displayName, string exePath, ref IntPtr hBig, ref IntPtr hSmall)
        {
            if (hwnd == IntPtr.Zero) return;
            try
            {
                if (hBig == IntPtr.Zero || hSmall == IntPtr.Zero)
                {
                    IntPtr hMod = GetModuleHandle(null);
                    if (hMod != IntPtr.Zero)
                    {
                        if (hBig == IntPtr.Zero) hBig = LoadImage(hMod, (IntPtr)32512, IMAGE_ICON, 48, 48, 0);
                        if (hSmall == IntPtr.Zero) hSmall = LoadImage(hMod, (IntPtr)32512, IMAGE_ICON, 16, 16, 0);
                    }
                }
                if (hBig != IntPtr.Zero)
                {
                    SendMessage(hwnd, WM_SETICON, (IntPtr)ICON_BIG, hBig);
                    SetClassIcon(hwnd, GCLP_HICON, hBig);
                }
                if (hSmall != IntPtr.Zero)
                {
                    SendMessage(hwnd, WM_SETICON, (IntPtr)ICON_SMALL, hSmall);
                    SetClassIcon(hwnd, GCLP_HICONSM, hSmall);
                }
            }
            catch { }

            try
            {
                Guid iid = new Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99");
                IPropertyStore store;
                if (SHGetPropertyStoreForWindow(hwnd, ref iid, out store) == 0 && store != null)
                {
                    try
                    {
                        Guid fmt = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3");
                        SetWindowStringProp(store, new PropertyKey(fmt, 5), appId);
                        if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
                        {
                            SetWindowStringProp(store, new PropertyKey(fmt, 2), "\"" + exePath + "\"");
                            SetWindowStringProp(store, new PropertyKey(fmt, 3), exePath + ",0");
                            SetWindowStringProp(store, new PropertyKey(fmt, 4), displayName);
                        }
                        store.Commit();
                    }
                    finally { Marshal.FinalReleaseComObject(store); }
                }
            }
            catch { }
        }

        public static void SetDarkScrollbars(Control c, bool dark)
        {
            if (c == null || !c.IsHandleCreated) return;
            try { SetWindowTheme(c.Handle, dark ? "DarkMode_Explorer" : "Explorer", null); } catch { }
        }

        public static void SetDarkTitlebar(IntPtr hwnd, bool dark)
        {
            if (hwnd == IntPtr.Zero) return;
            try
            {
                int v = dark ? 1 : 0;
                if (DwmSetWindowAttribute(hwnd, 20, ref v, 4) != 0)
                    DwmSetWindowAttribute(hwnd, 19, ref v, 4);
            }
            catch { }
        }

        public static void SetCueBanner(TextBox tb, string text)
        {
            if (tb == null || !tb.IsHandleCreated) return;
            try { SendMessage(tb.Handle, EM_SETCUEBANNER, (IntPtr)1, text); } catch { }
        }

        public static void TrimWorkingSet()
        {
            try
            {
                GC.Collect(GC.MaxGeneration, GCCollectionMode.Optimized, false);
                SetProcessWorkingSetSize(GetCurrentProcess(), (IntPtr)(-1), (IntPtr)(-1));
            }
            catch { }
        }
    }

    // ========================================================================
    // TINY STRICT RFC-8259 PURE-C# JSON PARSER (Zero System.Web.Extensions!)
    // ========================================================================
    internal static class MiniJson
    {
        public static object Parse(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            int idx = 0;
            object val = ParseValue(json, ref idx, 0);
            SkipWs(json, ref idx);
            if (idx != json.Length) throw new InvalidDataException("Unexpected trailing JSON data.");
            return val;
        }

        private static object ParseValue(string s, ref int i, int depth)
        {
            if (depth > 24) throw new InvalidDataException("JSON nesting too deep.");
            SkipWs(s, ref i);
            if (i >= s.Length) throw new InvalidDataException("Unexpected end of JSON.");
            char c = s[i];
            if (c == '{') return ParseObject(s, ref i, depth + 1);
            if (c == '[') return ParseArray(s, ref i, depth + 1);
            if (c == '"') return ParseString(s, ref i);
            if (c == 't' && MatchLit(s, ref i, "true")) return true;
            if (c == 'f' && MatchLit(s, ref i, "false")) return false;
            if (c == 'n' && MatchLit(s, ref i, "null")) return null;
            if (c == '-' || (c >= '0' && c <= '9')) return ParseNumber(s, ref i);
            throw new InvalidDataException("Invalid JSON token.");
        }

        private static Dictionary<string, object> ParseObject(string s, ref int i, int depth)
        {
            Dictionary<string, object> obj = new Dictionary<string, object>(StringComparer.Ordinal);
            i++; // '{'
            SkipWs(s, ref i);
            if (i < s.Length && s[i] == '}') { i++; return obj; }
            while (true)
            {
                SkipWs(s, ref i);
                if (i >= s.Length || s[i] != '"') throw new InvalidDataException("Expected JSON key.");
                string key = ParseString(s, ref i);
                SkipWs(s, ref i);
                if (i >= s.Length || s[i] != ':') throw new InvalidDataException("Expected ':' in JSON object.");
                i++;
                obj[key] = ParseValue(s, ref i, depth);
                SkipWs(s, ref i);
                if (i < s.Length && s[i] == ',') { i++; continue; }
                if (i < s.Length && s[i] == '}') { i++; return obj; }
                throw new InvalidDataException("Expected ',' or '}' in JSON object.");
            }
        }

        private static List<object> ParseArray(string s, ref int i, int depth)
        {
            List<object> arr = new List<object>();
            i++; // '['
            SkipWs(s, ref i);
            if (i < s.Length && s[i] == ']') { i++; return arr; }
            while (true)
            {
                arr.Add(ParseValue(s, ref i, depth));
                SkipWs(s, ref i);
                if (i < s.Length && s[i] == ',') { i++; continue; }
                if (i < s.Length && s[i] == ']') { i++; return arr; }
                throw new InvalidDataException("Expected ',' or ']' in JSON array.");
            }
        }

        private static string ParseString(string s, ref int i)
        {
            i++; // '"'
            StringBuilder sb = new StringBuilder();
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c == '\\')
                {
                    if (i >= s.Length) throw new InvalidDataException("Incomplete JSON escape.");
                    char e = s[i++];
                    if (e == '"' || e == '\\' || e == '/') sb.Append(e);
                    else if (e == 'b') sb.Append('\b');
                    else if (e == 'f') sb.Append('\f');
                    else if (e == 'n') sb.Append('\n');
                    else if (e == 'r') sb.Append('\r');
                    else if (e == 't') sb.Append('\t');
                    else if (e == 'u' && i + 4 <= s.Length)
                    {
                        int code;
                        if (!int.TryParse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                            throw new InvalidDataException("Invalid JSON unicode escape.");
                        sb.Append((char)code);
                        i += 4;
                    }
                    else throw new InvalidDataException("Invalid JSON escape.");
                }
                else
                {
                    sb.Append(c);
                }
            }
            throw new InvalidDataException("Unterminated JSON string.");
        }

        private static object ParseNumber(string s, ref int i)
        {
            int start = i;
            if (s[i] == '-') i++;
            while (i < s.Length && s[i] >= '0' && s[i] <= '9') i++;
            bool isFloat = false;
            if (i < s.Length && s[i] == '.') { isFloat = true; i++; while (i < s.Length && s[i] >= '0' && s[i] <= '9') i++; }
            if (i < s.Length && (s[i] == 'e' || s[i] == 'E'))
            {
                isFloat = true; i++;
                if (i < s.Length && (s[i] == '+' || s[i] == '-')) i++;
                while (i < s.Length && s[i] >= '0' && s[i] <= '9') i++;
            }
            string raw = s.Substring(start, i - start);
            if (!isFloat)
            {
                long lv;
                if (long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out lv)) return lv;
            }
            double dv;
            if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out dv)) return dv;
            throw new InvalidDataException("Invalid JSON number.");
        }

        private static bool MatchLit(string s, ref int i, string lit)
        {
            if (i + lit.Length > s.Length) return false;
            for (int k = 0; k < lit.Length; k++) if (s[i + k] != lit[k]) return false;
            i += lit.Length;
            return true;
        }

        private static void SkipWs(string s, ref int i)
        {
            while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n')) i++;
        }

        public static string SerializeStringMap(Dictionary<string, string> map)
        {
            StringBuilder sb = new StringBuilder(128);
            sb.Append('{');
            bool first = true;
            if (map != null)
            {
                foreach (KeyValuePair<string, string> kv in map)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    AppendJsonString(sb, kv.Key ?? "");
                    sb.Append(':');
                    AppendJsonString(sb, kv.Value ?? "");
                }
            }
            sb.Append('}');
            return sb.ToString();
        }

        private static void AppendJsonString(StringBuilder sb, string s)
        {
            sb.Append('"');
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '"') sb.Append("\\\"");
                else if (c == '\\') sb.Append("\\\\");
                else if (c == '\b') sb.Append("\\b");
                else if (c == '\f') sb.Append("\\f");
                else if (c == '\n') sb.Append("\\n");
                else if (c == '\r') sb.Append("\\r");
                else if (c == '\t') sb.Append("\\t");
                else if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                else sb.Append(c);
            }
            sb.Append('"');
        }
    }

    // ========================================================================
    // CRISP PNG-FRAME ICO DECODER + CUSTOM VECTOR GLYPHS (Zero Noise, Low RAM)
    // ========================================================================
    internal static class IconLoader
    {
        public static Bitmap LoadCrispIcon(string icoPath, int targetPx)
        {
            if (string.IsNullOrEmpty(icoPath) || !File.Exists(icoPath)) return null;
            try { return LoadCrispIconFromBytes(File.ReadAllBytes(icoPath), targetPx); }
            catch { return null; }
        }

        public static Bitmap LoadEmbeddedResourceIcon(string resourceName, int targetPx)
        {
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName))
                {
                    if (s == null) return null;
                    using (MemoryStream ms = new MemoryStream())
                    {
                        s.CopyTo(ms);
                        return LoadCrispIconFromBytes(ms.ToArray(), targetPx);
                    }
                }
            }
            catch { return null; }
        }

        public static Icon LoadEmbeddedWindowIcon(string resourceName)
        {
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName))
                {
                    if (s == null) return null;
                    using (MemoryStream ms = new MemoryStream())
                    {
                        s.CopyTo(ms);
                        ms.Position = 0;
                        return new Icon(ms);
                    }
                }
            }
            catch { return null; }
        }

        public static Bitmap LoadCrispIconFromBytes(byte[] data, int targetPx)
        {
            if (data == null || data.Length < 22) return null;
            try
            {
                int count = BitConverter.ToUInt16(data, 4);
                int bestOff = -1, bestLen = 0, bestDim = -1;
                for (int i = 0; i < count; i++)
                {
                    int e = 6 + i * 16;
                    if (e + 16 > data.Length) break;
                    int w = data[e] == 0 ? 256 : data[e];
                    int len = BitConverter.ToInt32(data, e + 8);
                    int off = BitConverter.ToInt32(data, e + 12);
                    if (off < 0 || len <= 8 || off + len > data.Length) continue;
                    bool isPng = (data[off] == 0x89 && data[off + 1] == 0x50 && data[off + 2] == 0x4E && data[off + 3] == 0x47);
                    if (isPng && w > bestDim)
                    {
                        bestDim = w; bestOff = off; bestLen = len;
                    }
                }
                if (bestOff >= 0)
                {
                    using (MemoryStream ms = new MemoryStream(data, bestOff, bestLen, false))
                    using (Image src = Image.FromStream(ms))
                    {
                        Bitmap dst = new Bitmap(targetPx, targetPx, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                        using (Graphics g = Graphics.FromImage(dst))
                        {
                            g.SmoothingMode = SmoothingMode.HighQuality;
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            g.DrawImage(src, 0, 0, targetPx, targetPx);
                        }
                        return dst;
                    }
                }
            }
            catch { }
            return null;
        }

        public static Bitmap DrawPlaceholderIcon(string appId, string title, Color accent, int sz)
        {
            Bitmap bmp = new Bitmap(sz, sz, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                float stroke = Math.Max(1.8f, sz * 0.045f);
                float pad = sz * 0.045f + stroke / 2f;
                float w = sz - 2f * pad;
                using (GraphicsPath gp = RoundRectF(pad, pad, w, w, w * 0.22f))
                using (LinearGradientBrush bg = new LinearGradientBrush(new RectangleF(pad, pad, w, w),
                    Color.FromArgb(42, 45, 52), Color.FromArgb(24, 26, 31), 135f))
                using (Pen bp = new Pen(Color.FromArgb(200, accent.R, accent.G, accent.B), stroke))
                {
                    g.FillPath(bg, gp);
                    g.DrawPath(bp, gp);
                }

                float cx = sz * 0.5f, cy = sz * 0.5f, u = sz * 0.22f;
                using (Pen p = new Pen(accent, Math.Max(1.8f, sz * 0.044f)))
                using (SolidBrush br = new SolidBrush(accent))
                {
                    p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
                    if (appId == "nillyview")
                    {
                        g.DrawRectangle(p, cx - u, cy - u * 0.78f, u * 2f, u * 1.56f);
                        g.FillEllipse(br, cx - u * 0.52f, cy - u * 0.42f, u * 0.36f, u * 0.36f);
                        g.DrawLines(p, new PointF[] {
                            new PointF(cx - u * 0.8f, cy + u * 0.55f),
                            new PointF(cx - u * 0.15f, cy - u * 0.08f),
                            new PointF(cx + u * 0.22f, cy + u * 0.28f),
                            new PointF(cx + u * 0.55f, cy - u * 0.02f),
                            new PointF(cx + u * 0.85f, cy + u * 0.55f)
                        });
                    }
                    else if (appId == "nillydoc")
                    {
                        g.DrawRectangle(p, cx - u * 0.72f, cy - u * 0.92f, u * 1.44f, u * 1.84f);
                        using (Font f = new Font("Segoe UI", sz * 0.20f, FontStyle.Bold, GraphicsUnit.Pixel))
                        {
                            SizeF m = g.MeasureString("PDF", f);
                            g.DrawString("PDF", f, br, cx - m.Width / 2f, cy - m.Height / 2f + 1f);
                        }
                    }
                    else if (appId == "nillynote")
                    {
                        g.DrawRectangle(p, cx - u * 0.78f, cy - u * 0.88f, u * 1.56f, u * 1.76f);
                        g.DrawLine(p, cx - u * 0.44f, cy - u * 0.36f, cx + u * 0.44f, cy - u * 0.36f);
                        g.DrawLine(p, cx - u * 0.44f, cy + u * 0.02f, cx + u * 0.44f, cy + u * 0.02f);
                        g.DrawLine(p, cx - u * 0.44f, cy + u * 0.40f, cx + u * 0.16f, cy + u * 0.40f);
                    }
                    else if (appId == "nillycode")
                    {
                        g.DrawLines(p, new PointF[] { new PointF(cx - u * 0.42f, cy - u * 0.52f), new PointF(cx - u * 0.92f, cy), new PointF(cx - u * 0.42f, cy + u * 0.52f) });
                        g.DrawLines(p, new PointF[] { new PointF(cx + u * 0.42f, cy - u * 0.52f), new PointF(cx + u * 0.92f, cy), new PointF(cx + u * 0.42f, cy + u * 0.52f) });
                        g.DrawLine(p, cx + u * 0.14f, cy - u * 0.62f, cx - u * 0.14f, cy + u * 0.62f);
                    }
                    else if (appId == "nillycalc")
                    {
                        g.DrawRectangle(p, cx - u * 0.78f, cy - u * 0.88f, u * 1.56f, u * 1.76f);
                        g.DrawLine(p, cx - u * 0.46f, cy - u * 0.42f, cx + u * 0.46f, cy - u * 0.42f);
                        float d = u * 0.24f;
                        g.FillEllipse(br, cx - u * 0.48f, cy - u * 0.04f, d, d);
                        g.FillEllipse(br, cx - d * 0.5f, cy - u * 0.04f, d, d);
                        g.FillEllipse(br, cx + u * 0.24f, cy - u * 0.04f, d, d);
                        g.FillEllipse(br, cx - u * 0.48f, cy + u * 0.36f, d, d);
                        g.FillEllipse(br, cx - d * 0.5f, cy + u * 0.36f, d, d);
                        g.FillEllipse(br, cx + u * 0.24f, cy + u * 0.36f, d, d);
                    }
                    else if (appId == "nillybatch")
                    {
                        g.DrawRectangle(p, cx - u * 0.82f, cy - u * 0.78f, u * 1.24f, u * 1.18f);
                        g.DrawRectangle(p, cx - u * 0.42f, cy - u * 0.38f, u * 1.24f, u * 1.18f);
                    }
                    else if (appId == "nillymedia")
                    {
                        PointF[] tri = new PointF[] { new PointF(cx - u * 0.55f, cy - u * 0.78f), new PointF(cx + u * 0.78f, cy), new PointF(cx - u * 0.55f, cy + u * 0.78f) };
                        g.FillPolygon(br, tri);
                    }
                    else if (appId == "nillyquicksnap")
                    {
                        float k = u * 0.84f, arm = u * 0.46f;
                        g.DrawLines(p, new PointF[] { new PointF(cx - k, cy - k + arm), new PointF(cx - k, cy - k), new PointF(cx - k + arm, cy - k) });
                        g.DrawLines(p, new PointF[] { new PointF(cx + k - arm, cy - k), new PointF(cx + k, cy - k), new PointF(cx + k, cy - k + arm) });
                        g.DrawLines(p, new PointF[] { new PointF(cx - k, cy + k - arm), new PointF(cx - k, cy + k), new PointF(cx - k + arm, cy + k) });
                        g.DrawLines(p, new PointF[] { new PointF(cx + k - arm, cy + k), new PointF(cx + k, cy + k), new PointF(cx + k, cy + k - arm) });
                        g.FillEllipse(br, cx - u * 0.22f, cy - u * 0.22f, u * 0.44f, u * 0.44f);
                    }
                    else if (appId == "nillydisk")
                    {
                        g.DrawEllipse(p, cx - u * 0.85f, cy - u * 0.85f, u * 1.7f, u * 1.7f);
                        g.DrawLine(p, cx, cy, cx, cy - u * 0.85f);
                        g.DrawLine(p, cx, cy, cx + u * 0.72f, cy + u * 0.42f);
                    }
                    else if (appId == "pcmanager")
                    {
                        PointF[] sh = new PointF[] {
                            new PointF(cx, cy - u * 0.95f),
                            new PointF(cx + u * 0.82f, cy - u * 0.56f),
                            new PointF(cx + u * 0.72f, cy + u * 0.28f),
                            new PointF(cx, cy + u * 0.95f),
                            new PointF(cx - u * 0.72f, cy + u * 0.28f),
                            new PointF(cx - u * 0.82f, cy - u * 0.56f)
                        };
                        g.DrawPolygon(p, sh);
                        g.DrawLines(p, new PointF[] { new PointF(cx - u * 0.34f, cy + u * 0.04f), new PointF(cx - u * 0.06f, cy + u * 0.32f), new PointF(cx + u * 0.38f, cy - u * 0.24f) });
                    }
                    else if (appId == "nillyclip")
                    {
                        g.DrawRectangle(p, cx - u * 0.74f, cy - u * 0.72f, u * 1.48f, u * 1.62f);
                        g.DrawRectangle(p, cx - u * 0.38f, cy - u * 0.96f, u * 0.76f, u * 0.42f);
                        g.DrawLine(p, cx - u * 0.38f, cy + u * 0.06f, cx + u * 0.38f, cy + u * 0.06f);
                        g.DrawLine(p, cx - u * 0.38f, cy + u * 0.44f, cx + u * 0.22f, cy + u * 0.44f);
                    }
                    else if (appId == "nillyzip")
                    {
                        g.DrawRectangle(p, cx - u * 0.72f, cy - u * 0.88f, u * 1.44f, u * 1.76f);
                        float tw = u * 0.30f, th = u * 0.14f;
                        for (int z = 0; z < 4; z++)
                        {
                            float zy = cy - u * 0.62f + z * u * 0.25f;
                            float zx = (z % 2 == 0) ? (cx - tw - 1f) : (cx + 1f);
                            g.FillRectangle(br, zx, zy, tw, th);
                        }
                        g.DrawRectangle(p, cx - u * 0.22f, cy + u * 0.36f, u * 0.44f, u * 0.44f);
                    }
                    else if (appId == "nillysearch")
                    {
                        float r = u * 0.56f;
                        g.DrawEllipse(p, cx - u * 0.72f, cy - u * 0.72f, r * 2f, r * 2f);
                        g.DrawLine(p, cx + u * 0.20f, cy + u * 0.20f, cx + u * 0.76f, cy + u * 0.76f);
                    }
                    else if (appId == "hub")
                    {
                        // Always-crisp 4-square NillyHub emblem (even when NillyHub.exe runs solo without .ico!)
                        float gap = sz * 0.06f;
                        float cell = (w - sz * 0.30f - gap) / 2f;
                        float x0 = (sz - (cell * 2f + gap)) / 2f;
                        float y0 = x0;
                        float cr = Math.Max(2f, cell * 0.28f);
                        Color[] cols = new Color[]
                        {
                            Color.FromArgb(252, 150, 31),
                            Color.FromArgb(102, 217, 239),
                            Color.FromArgb(249, 38, 114),
                            Color.FromArgb(166, 226, 46)
                        };
                        for (int q = 0; q < 4; q++)
                        {
                            float qx = x0 + (q % 2) * (cell + gap);
                            float qy = y0 + (q / 2) * (cell + gap);
                            using (GraphicsPath qp = RoundRectF(qx, qy, cell, cell, cr))
                            using (SolidBrush qb = new SolidBrush(cols[q]))
                                g.FillPath(qb, qp);
                        }
                    }
                    else
                    {
                        string mono = title.StartsWith("Nilly") && title.Length > 5 ? title.Substring(5, 1).ToUpper() : title.Substring(0, 1).ToUpper();
                        using (Font f = new Font("Segoe UI", sz * 0.36f, FontStyle.Bold, GraphicsUnit.Pixel))
                        {
                            SizeF m = g.MeasureString(mono, f);
                            g.DrawString(mono, f, br, (sz - m.Width) / 2f, (sz - m.Height) / 2f + 1f);
                        }
                    }
                }
            }
            return bmp;
        }

        public static GraphicsPath RoundRectF(float x, float y, float w, float h, float r)
        {
            GraphicsPath p = new GraphicsPath();
            float d = r * 2f;
            p.AddArc(x, y, d, d, 180, 90);
            p.AddArc(x + w - d, y, d, d, 270, 90);
            p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            p.AddArc(x, y + h - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    internal sealed class SuiteApp
    {
        public string Id;
        public string DisplayName;
        public string ShortTag;
        public string Description;
        public string FolderName;
        public string LaunchFile;
        public string ProcessName;
        public string IconFile;
        public string RepoName;
        public string SiteUrl;
        public Color AccentColor;
        public bool Featured;

        public string LocalDir;
        public string LocalLaunchPath;
        public bool IsInstalled;
        public long LocalExeBytes;
        public string LocalVersion;

        public bool FoundOnGitHub;
        public string RemoteVersion;
        public bool HasUpdate;
        public bool Busy;

        // Windows Default vs Nilly resource comparison fields (for ⓘ Info dialog)
        public string Replaces;
        public string DiskNilly;
        public string DiskWin;
        public string RamNilly;
        public string RamWin;
        public string CpuGpuNilly;
        public string CpuGpuWin;
    }

    internal sealed class PublicRelease
    {
        public string Tag;
        public string Sha256;
        public long Bytes;
    }

    internal sealed class SignedReleaseIndex
    {
        public Dictionary<string, PublicRelease> Releases;
        public string CatalogHash;
    }

    internal static class GitHubClient
    {
        public const string OWNER = "nillynp";
        private const string ReleaseKeyModulus = "tCFC5S2Qb1NWbqGFjXYG7Tq1+WUk1LFpUOYj0tNLdBoQue99nkMlOW/Bec6XFyf05qw/RvV99W9QQ0Bdkvi15M/YtIDWMDEpw30VcToujA3EZibgcbPU4ucML2JdqGefo6pJurV3wz46k2hK7JnMjdzMhN0Sd3YS0a2cOCqwB8AOx51lkdbGkkqHpI7rfW011vuHGFHqhNCMHK+KFGcT8NvtTWfYUwcAdloXHIDoGSqAVBKcD/eNUOpm/5G9gidqbaH/mB+Z25fK3ox4NG7TTaqIqQrj47pJ5byeWwt4WzWV9aBBKVagAke7bKRlcbbWlC0LM0/AxKFIhJOzI3cluDGJl7WWXTwBG9RtbfCTvCoOElhSFnBC3WaaTMAiDJ8F1TF7+PrbnTTMupAgmTUL9meu8koETQs+DOq+kbMf569m2bH4ARvdGfsU+v3YsBCcozTclOGU8+lsq73edOCGditra8sTyo8tRWkZWXpOf5IwYt3/9hZN0yIwE9lHuoDB";
        private const string RecoveryReleaseKeyModulus = "yqm/5Lv1/I19cetaEQ6uDpwWPG9HjPh4AfWq4UIbO6aq502S6oHoRqIUcerAAoF6hVDkJu+cT06RX6tM5coI9SBmNEuzPSl/XANXJubhUS7R3ofO1B0S5Vre5jWBcfWb0cNJAV2HO9sbpHtwe6m5vRQKyNS8Bq8ax+STJIGnBwz8gQ2WQjbuud2gA2boXcwQsFQlhpw9eXhxDupIhOPczCbiZpTC359FpHbAfKQ/r9S5jREloBbVqlWCrUzPSKGGJHZwfBMHMt2Xv/6CeBNovzz6ozUbFga+qUAQ/9Q2icpO142LFQA1Iroa1avlvKpZUWD3nvHsK5So7j97b9M0tQXOh1SN0HvKug8hau3SV2AfwfWe55LdJHFteHe9SJR9BQw2gzz+71tHma3BFMIod2Wfk6WdP/CkQGHAUNCkGXSoNdZDXxIWGN26boMTbIioaABZYEOv3UKKhaMtuAgq5DmfLr3GAraq4T33+l6DxfMVD8rGZdCXJLRUf1QCTFtB";

        private static readonly object ReleaseIndexLock = new object();

        internal static void ConfigureTls()
        {
            try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)12288 | SecurityProtocolType.Tls12; }
            catch { ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12; }
        }

        static GitHubClient()
        {
            ConfigureTls();
        }

        // Clients use the public static files, not the rate-limited GitHub API.
        private static string HttpGetConditional(string url, string etag, out string newEtag)
        {
            newEtag = null;
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "NillyHub/1.6 (https://nillygraphics.com/)";
            req.AllowAutoRedirect = false;
            req.UseDefaultCredentials = false;
            req.CachePolicy = new RequestCachePolicy(RequestCacheLevel.BypassCache);
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            req.Timeout = 12000;
            req.ReadWriteTimeout = 15000;
            if (!string.IsNullOrEmpty(etag)) req.Headers[HttpRequestHeader.IfNoneMatch] = etag;
            try
            {
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                {
                    if (resp.StatusCode == HttpStatusCode.NotModified) return null;
                    if (resp.StatusCode != HttpStatusCode.OK)
                        throw new IOException("Μη αναμενόμενη απόκριση καταλόγου.");
                    newEtag = resp.Headers["ETag"];
                    using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                    {
                        char[] buffer = new char[4096];
                        StringBuilder text = new StringBuilder();
                        int count;
                        while ((count = sr.Read(buffer, 0, buffer.Length)) != 0)
                        {
                            if (text.Length + count > 256 * 1024)
                                throw new InvalidDataException("Ο κατάλογος είναι πολύ μεγάλος.");
                            text.Append(buffer, 0, count);
                        }
                        return text.ToString();
                    }
                }
            }
            catch (WebException wex)
            {
                HttpWebResponse hr = wex.Response as HttpWebResponse;
                if (hr != null)
                {
                    HttpStatusCode status = hr.StatusCode;
                    hr.Close();
                    if (status == HttpStatusCode.NotModified) return null;
                }
                throw;
            }
        }

        private static string GetStr(Dictionary<string, object> o, string key)
        {
            object v;
            return o.TryGetValue(key, out v) ? (v as string) : null;
        }

        private static readonly object PrefixLock = new object();
        private static readonly Dictionary<string, string> PackagePrefixes = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "nillyview-pro", "NillyView-Pro" },
            { "nillydoc-pro", "NillyDoc-Pro" },
            { "nillynote-pro", "NillyNote-Pro" },
            { "nillycode-pro", "NillyCode-Pro" },
            { "nillycalc-pro", "NillyCalc-Pro" },
            { "nillybatch-pro", "NillyBatch-Pro" },
            { "nillymedia-lite", "NillyMedia-Lite" },
            { "nillyquicksnap", "NillyQuickSnap" },
            { "nillydisk-pro", "NillyDisk-Pro" },
            { "nilly-pc-manager-tools", "Nilly-PC-Manager-Tools" },
            { "nillyclip-pro", "NillyClip-Pro" },
            { "nillyzip-pro", "NillyZip-Pro" },
            { "nillysearch-pro", "NillySearch-Pro" },
            { "nillytask-pro", "NillyTask-Pro" },
            { "nillyfiles-pro", "NillyFiles-Pro" },
            { "nillyuninstall-pro", "NillyUninstall-Pro" },
            { "nillynet-pro", "NillyNet-Pro" },
            { "nillyfont-pro", "NillyFont-Pro" },
            { "nillyhub", "NillyHub" }
        };

        public static void RegisterDynamicPrefix(string repoName, string packagePrefix)
        {
            if (string.IsNullOrEmpty(repoName) || string.IsNullOrEmpty(packagePrefix)) return;
            if (!Regex.IsMatch(repoName, @"^[a-z0-9\-]{3,40}$") || !Regex.IsMatch(packagePrefix, @"^[A-Za-z0-9\-]{3,40}$"))
                return;
            lock (PrefixLock) { PackagePrefixes[repoName] = packagePrefix; }
        }

        public static string FetchLiveCatalogJson(string suiteRoot, bool allowConditional, SignedReleaseIndex verifiedIndex)
        {
            return FetchPublicJson(suiteRoot, "catalog", allowConditional, delegate(string json)
            {
                if (!CatalogHashMatches(json, verifiedIndex.CatalogHash))
                    throw new InvalidDataException("Ο κατάλογος εφαρμογών δεν αντιστοιχεί στην υπογεγραμμένη έκδοση.");
                Dictionary<string, object> root = MiniJson.Parse(json) as Dictionary<string, object>;
                object apps;
                if (root == null || !root.TryGetValue("apps", out apps) || !(apps is List<object>))
                    throw new InvalidDataException("Μη έγκυρος κατάλογος εφαρμογών.");
            });
        }

        private static string FetchPublicJson(string suiteRoot, string name, bool allowConditional, Action<string> validate)
        {
            string url = "https://raw.githubusercontent.com/" + OWNER + "/nillyhub/main/" + name + ".json";
            string cacheFile = Path.Combine(suiteRoot, ".nillyhub_" + name + ".json");
            string etagFile = Path.Combine(suiteRoot, ".nillyhub_" + name + ".etag");
            string prevEtag = null;
            if (allowConditional && File.Exists(etagFile) && File.Exists(cacheFile))
            {
                try { prevEtag = File.ReadAllText(etagFile, Encoding.UTF8).Trim(); } catch { }
            }
            string newEtag;
            string json = HttpGetConditional(url, prevEtag, out newEtag);
            if (json == null)
            {
                try
                {
                    json = ReadSmallJsonFile(cacheFile);
                    validate(json);
                    return json;
                }
                catch { json = HttpGetConditional(url, null, out newEtag); }
            }
            if (string.IsNullOrEmpty(json)) throw new InvalidDataException("Κενός κατάλογος διανομής.");
            validate(json);
            try
            {
                if (File.Exists(etagFile)) File.Delete(etagFile);
                File.WriteAllText(cacheFile, json, Encoding.UTF8);
                if (!string.IsNullOrEmpty(newEtag)) File.WriteAllText(etagFile, newEtag, Encoding.UTF8);
            }
            catch { }
            return json;
        }

        private static string ReadSmallJsonFile(string path)
        {
            if (new FileInfo(path).Length > 1024 * 1024) throw new InvalidDataException("Cache too large.");
            return File.ReadAllText(path, Encoding.UTF8);
        }

        public static SignedReleaseIndex FetchReleaseIndex(string suiteRoot, bool allowConditional)
        {
            lock (ReleaseIndexLock)
            {
                SignedReleaseIndex releases = null;
                FetchPublicJson(suiteRoot, "releases", allowConditional, delegate(string json) { releases = ReadSignedReleaseIndex(json); });
                return releases;
            }
        }

        public static SignedReleaseIndex LoadCachedReleaseIndex(string suiteRoot)
        {
            try { return ReadSignedReleaseIndex(ReadSmallJsonFile(Path.Combine(suiteRoot, ".nillyhub_releases.json"))); }
            catch { return null; }
        }

        public static Dictionary<string, PublicRelease> ParseReleaseIndex(string json)
        {
            return ReadSignedReleaseIndex(json).Releases;
        }

        private static SignedReleaseIndex ReadSignedReleaseIndex(string json)
        {
            Dictionary<string, object> root = string.IsNullOrEmpty(json) || json.Length > 256 * 1024
                ? null : MiniJson.Parse(json) as Dictionary<string, object>;
            object schema, entries;
            if (root == null || !root.TryGetValue("schema", out schema) || !object.Equals(schema, 1L) ||
                !root.TryGetValue("releases", out entries) || !(entries is Dictionary<string, object>))
                throw new InvalidDataException("Μη έγκυρος κατάλογος εκδόσεων.");

            Dictionary<string, PublicRelease> result = new Dictionary<string, PublicRelease>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, object> item in (Dictionary<string, object>)entries)
            {
                Dictionary<string, object> entry = item.Value as Dictionary<string, object>;
                if (entry == null || !Regex.IsMatch(item.Key, @"\A[a-z0-9-]{3,40}\z"))
                    throw new InvalidDataException("Μη έγκυρη εγγραφή έκδοσης.");
                string tag = GetStr(entry, "tag");
                string hash = GetStr(entry, "sha256");
                object size;
                if (tag == null || !Regex.IsMatch(tag, @"\Av[0-9]{1,6}(\.[0-9]{1,6}){1,2}\z") ||
                    hash == null || !Regex.IsMatch(hash, @"\A[0-9a-f]{64}\z") ||
                    !entry.TryGetValue("bytes", out size) || !(size is long) || (long)size <= 0 ||
                    (long)size > 32L * 1024 * 1024)
                    throw new InvalidDataException("Η έκδοση δεν έχει έγκυρα στοιχεία ZIP ή SHA-256.");
                result.Add(item.Key, new PublicRelease { Tag = tag, Sha256 = hash, Bytes = (long)size });
            }
            if (!result.ContainsKey("nillyhub")) throw new InvalidDataException("Λείπει η έκδοση NillyHub.");
            string catalogHash = GetStr(root, "catalogSha256");
            string sig = GetStr(root, "signature");
            object rawKey;
            string keyId = root.TryGetValue("keyId", out rawKey) ? rawKey as string : "primary-v1";
            string modulus;
            if (keyId == "primary-v1") modulus = ReleaseKeyModulus;
            else if (keyId == "recovery-v1") modulus = RecoveryReleaseKeyModulus;
            else throw new InvalidDataException("Μη αναγνωρισμένο κλειδί υπογραφής καταλόγου.");
            if (catalogHash == null || !Regex.IsMatch(catalogHash, @"\A[0-9a-f]{64}\z") ||
                sig == null || sig.Length != 512 || !VerifyReleaseSignature(result, catalogHash, sig, modulus))
                throw new InvalidDataException("Η ψηφιακή υπογραφή του καταλόγου εκδόσεων δεν είναι έγκυρη.");
            return new SignedReleaseIndex { Releases = result, CatalogHash = catalogHash };
        }

        private static bool VerifyReleaseSignature(Dictionary<string, PublicRelease> releases, string catalogHash, string signature, string modulus)
        {
            byte[] sig;
            try { sig = Convert.FromBase64String(signature); }
            catch (FormatException) { return false; }
            if (sig.Length != 384) return false;
            string[] names = new string[releases.Count];
            releases.Keys.CopyTo(names, 0);
            Array.Sort(names, StringComparer.Ordinal);
            StringBuilder data = new StringBuilder("NillyHub catalog v1\n");
            data.Append(catalogHash).Append('\n');
            foreach (string repo in names)
            {
                PublicRelease row = releases[repo];
                data.Append(repo).Append('\t').Append(row.Tag).Append('\t').Append(row.Sha256).Append('\t')
                    .Append(row.Bytes.ToString(CultureInfo.InvariantCulture)).Append('\n');
            }
            try
            {
                using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider(new CspParameters(24)))
                {
                    rsa.PersistKeyInCsp = false;
                    rsa.ImportParameters(new RSAParameters {
                        Modulus = Convert.FromBase64String(modulus), Exponent = new byte[] { 1, 0, 1 }
                    });
                    return rsa.VerifyData(Encoding.ASCII.GetBytes(data.ToString()), CryptoConfig.MapNameToOID("SHA256"), sig);
                }
            }
            catch (CryptographicException) { return false; }
        }

        public static bool CatalogHashMatches(string text, string expected)
        {
            if (string.IsNullOrEmpty(text) || text.Length > 256 * 1024) return false;
            using (SHA256 sha = SHA256.Create())
            {
                string hash = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text.Replace("\r\n", "\n")))).Replace("-", "");
                return hash.Equals(expected, StringComparison.OrdinalIgnoreCase);
            }
        }

        public static string GetCachedIconPath(string suiteRoot, string repoName)
        {
            if (string.IsNullOrEmpty(suiteRoot) || string.IsNullOrEmpty(repoName)) return null;
            return Path.Combine(suiteRoot, ".iconcache", repoName + ".ico");
        }

        public static bool EnsureRemoteIconCached(SuiteApp app, string suiteRoot)
        {
            if (app == null || string.IsNullOrEmpty(app.RepoName) || string.IsNullOrEmpty(app.IconFile) || string.IsNullOrEmpty(suiteRoot))
                return false;
            try
            {
                string cacheDir = Path.Combine(suiteRoot, ".iconcache");
                Directory.CreateDirectory(cacheDir);
                string dst = Path.Combine(cacheDir, app.RepoName + ".ico");
                if (File.Exists(dst) && new FileInfo(dst).Length > 100) return false;

                string url = "https://raw.githubusercontent.com/" + OWNER + "/" + app.RepoName + "/main/" + app.IconFile;
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.UserAgent = "NillyHub/1.6 (https://nillygraphics.com/)";
                req.AllowAutoRedirect = false;
                req.UseDefaultCredentials = false;
                req.CachePolicy = new RequestCachePolicy(RequestCacheLevel.NoCacheNoStore);
                req.Timeout = 8000;
                req.ReadWriteTimeout = 8000;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream s = resp.GetResponseStream())
                using (MemoryStream ms = new MemoryStream())
                {
                    byte[] buf = new byte[8192];
                    int n;
                    while ((n = s.Read(buf, 0, buf.Length)) > 0)
                    {
                        ms.Write(buf, 0, n);
                        if (ms.Length > 256 * 1024) return false;
                    }
                    byte[] bytes = ms.ToArray();
                    // Verify genuine ICO header (00 00 01 00)
                    if (bytes.Length < 64 || bytes[0] != 0 || bytes[1] != 0 || bytes[2] != 1 || bytes[3] != 0)
                        return false;
                    File.WriteAllBytes(dst, bytes);
                    return true;
                }
            }
            catch { return false; }
        }

        public static string LoadCachedCatalogJson(string suiteRoot, SignedReleaseIndex verifiedIndex)
        {
            try
            {
                string cacheFile = Path.Combine(suiteRoot, ".nillyhub_catalog.json");
                if (File.Exists(cacheFile))
                {
                    string json = ReadSmallJsonFile(cacheFile);
                    if (CatalogHashMatches(json, verifiedIndex.CatalogHash)) return json;
                }
            }
            catch { }
            return null;
        }

        public static bool TryParseTagVersion(string tag, out Version ver)
        {
            ver = null;
            if (string.IsNullOrEmpty(tag)) return false;
            string s = tag.Trim();
            if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase)) s = s.Substring(1);
            string[] parts = s.Split('.');
            if (parts.Length < 2 || parts.Length > 4) return false;
            int maj, min, pat = 0;
            if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out maj)) return false;
            if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out min)) return false;
            if (parts.Length >= 3 && !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out pat)) return false;
            if (maj < 0 || min < 0 || pat < 0) return false;
            int rev=0;
            if(parts.Length==4 && (!int.TryParse(parts[3],NumberStyles.None,CultureInfo.InvariantCulture,out rev) || rev<0)) return false;
            ver = new Version(maj, min, pat, rev);
            return true;
        }

        public static string NormalizeVersionTag(string raw)
        {
            Version v;
            if (!TryParseTagVersion(raw, out v)) return null;
            if(v.Revision>0) return "v"+v.ToString(4);
            return v.Build > 0
                ? string.Format(CultureInfo.InvariantCulture, "v{0}.{1}.{2}", v.Major, v.Minor, v.Build)
                : string.Format(CultureInfo.InvariantCulture, "v{0}.{1}", v.Major, v.Minor);
        }

        private static string PortableZipUrl(string repoName, string tag)
        {
            string prefix;
            lock (PrefixLock)
            {
                if (!PackagePrefixes.TryGetValue(repoName, out prefix))
                    throw new InvalidOperationException("Το repository δεν ανήκει στη λίστα πακέτων Nilly.");
            }
            return "https://github.com/" + OWNER + "/" + repoName + "/releases/download/" + tag + "/" + prefix + "-" + tag + "-Portable.zip";
        }

        public static void DownloadVerifiedZip(string url, string destination, string expectedHash, long expectedBytes)
        {
            Exception lastErr = null;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                try
                {
                    if (File.Exists(destination)) try { File.Delete(destination); } catch { }
                    if (!url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("Επιτρέπονται μόνο κρυπτογραφημένες λήψεις HTTPS.");
                    HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
                    request.UserAgent = "NillyHub/1.6 (https://nillygraphics.com/)";
                    request.UseDefaultCredentials = false;
                    request.CachePolicy = new RequestCachePolicy(RequestCacheLevel.BypassCache);
                    request.Timeout = 20000;
                    request.ReadWriteTimeout = 20000;
                    using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
                    using (Stream incoming = response.GetResponseStream())
                    using (FileStream output = new FileStream(destination, FileMode.Create, FileAccess.Write))
                    {
                        byte[] buffer = new byte[32768];
                        long count = 0;
                        int read;
                        while ((read = incoming.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            count += read;
                            if (count > expectedBytes) throw new InvalidDataException("Το ZIP είναι μεγαλύτερο από το δηλωμένο.");
                            output.Write(buffer, 0, read);
                        }
                        if (count != expectedBytes) throw new InvalidDataException("Το ZIP έχει διαφορετικό μέγεθος.");
                    }
                    using (SHA256 sha = SHA256.Create())
                    using (FileStream file = File.OpenRead(destination))
                    {
                        string actual = BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "");
                        if (!actual.Equals(expectedHash, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException("Το SHA-256 του ZIP δεν συμφωνεί.");
                    }
                    return;
                }
                catch (InvalidDataException)
                {
                    try { if (File.Exists(destination)) File.Delete(destination); } catch { }
                    throw;
                }
                catch (Exception ex)
                {
                    lastErr = ex;
                    try { if (File.Exists(destination)) File.Delete(destination); } catch { }
                    if (attempt == 0) Thread.Sleep(450);
                }
            }
            if (lastErr != null) throw lastErr;
        }

        public static void DownloadVerifiedRelease(string repoName, string destination, Action<string> onProgress, string localTag, out string tag)
        {
            PublicRelease release;
            if (!FetchReleaseIndex(SuiteCatalog.DetectSuiteRoot(), true).Releases.TryGetValue(repoName, out release))
                throw new FileNotFoundException("Δεν υπάρχει δημόσιο, επαληθεύσιμο ZIP για αυτή την εφαρμογή.");
            tag = release.Tag;
            Version local, remote;
            if (TryParseTagVersion(localTag, out local) && TryParseTagVersion(tag, out remote) && remote < local)
                throw new InvalidOperationException("Η δημόσια έκδοση είναι παλαιότερη από την εγκατεστημένη.");
            if (onProgress != null) onProgress("Λήψη & SHA-256 έλεγχος (" + tag + ")...");
            DownloadVerifiedZip(PortableZipUrl(repoName, tag), destination, release.Sha256, release.Bytes);
        }
    }

    internal static class SuiteCatalog
    {
        public static string DetectSuiteRoot()
        {
            string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NillySuite");
            Directory.CreateDirectory(path);
            return path;
        }

        public static List<SuiteApp> BuildDefaultCatalog()
        {
            List<SuiteApp> list = new List<SuiteApp>();
            list.Add(Make("nillyview", "NillyView Pro", "Image & RAW", "Επαγγελματικός Προβολέας Εικόνων & RAW (65+ formats)", "NillyViewPro", "NillyViewPro.exe", "NillyViewPro", "NillyViewPro.ico", "nillyview-pro", "https://nillygraphics.com/product/nillyview-pro/el/", Color.FromArgb(102, 217, 239)));
            list.Add(Make("nillydoc", "NillyDoc Pro", "PDF Studio", "Πανάλαφρος Acrobat-Style PDF Viewer & Editor", "NillyDocPro", "NillyDocPro.exe", "NillyDocPro", "NillyDocPro.ico", "nillydoc-pro", "https://nillygraphics.com/product/nillydoc-pro-windows/el/", Color.FromArgb(249, 38, 114)));
            list.Add(Make("nillynote", "NillyNote Pro", "Pro Notepad", "Pro Σημειωματάριο Windows 11 με καρτέλες & Auto-Session", "NillyNotePro", "NillyNotePro.exe", "NillyNotePro", "NillyNotePro.ico", "nillynote-pro", "https://nillygraphics.com/product/nillynote-pro/el/", Color.FromArgb(166, 226, 46)));
            list.Add(Make("nillycode", "NillyCode Pro", "Code Editor", "Sublime-Style Code Editor (Monokai, Minimap, Diff)", "NillyCodePro", "NillyCodePro.exe", "NillyCodePro", "NillyCodePro.ico", "nillycode-pro", "https://nillygraphics.com/product/nillycode-pro/el/", Color.FromArgb(252, 150, 31)));
            list.Add(Make("nillycalc", "NillyCalc Pro", "DPI & CMYK", "Υπολογιστής Γραφίστα (DPI, CMYK, Πιπέτα, ΦΠΑ & m²)", "NillyCalcPro", "NillyCalcPro.exe", "NillyCalcPro", "NillyCalcPro.ico", "nillycalc-pro", "https://nillygraphics.com/product/nillycalc-pro/el/", Color.FromArgb(166, 226, 46)));
            list.Add(Make("nillybatch", "NillyBatch Pro", "Batch & SEO", "Μαζική Αλλαγή Εικόνων, Watermark & Greeklish Renamer", "NillyBatchPro", "NillyBatchPro.exe", "NillyBatchPro", "NillyBatchPro.ico", "nillybatch-pro", "https://nillygraphics.com/product/nillybatch-pro/el/", Color.FromArgb(249, 38, 114)));
            list.Add(Make("nillymedia", "NillyMedia Lite", "Media & WAV", "Πανάλαφρος Video/Audio Player & 1-Click WAV Recorder", "NillyMediaLite", "NillyMediaLite.exe", "NillyMediaLite", "NillyMediaLite.ico", "nillymedia-lite", "https://nillygraphics.com/product/nillymedia-lite/el/", Color.FromArgb(166, 226, 46)));
            list.Add(Make("nillyquicksnap", "NillyQuickSnap", "Screen & Ruler", "Snipping Tool + Live Pixel Ruler + Blur/Σχεδίαση", "NillyQuickSnap", "NillyQuickSnap.exe", "NillyQuickSnap", "NillyQuickSnap.ico", "nillyquicksnap", "https://nillygraphics.com/product/nillyquicksnap/el/", Color.FromArgb(102, 217, 239)));
            list.Add(Make("nillydisk", "NillyDisk Pro", "Disk Treemap", "Αναλυτής Δίσκου, Treemap, SHA-256 Διπλότυπα & Cleaner", "NillyDiskPro", "NillyDiskPro.exe", "NillyDiskPro", "NillyDiskPro.ico", "nillydisk-pro", "https://nillygraphics.com/product/nillydisk-pro/el/", Color.FromArgb(252, 150, 31)));
            list.Add(Make("pcmanager", "PC Manager", "System Suite", "All-in-One Studio & Windows Maintenance Suite", "PCManagerLite", "Launch_PCManagerLite.vbs", "", "PCManagerLite.ico", "nilly-pc-manager-tools", "https://nillygraphics.com/product/nilly-pc-manager-tools/el/", Color.FromArgb(102, 217, 239)));
            list.Add(Make("nillyclip", "NillyClip Pro", "Clipboard & Vault", "Ιστορικό προχείρου & Double-Layer Κλειδοθήκη (AES-256 + DPAPI Vault)", "NillyClipPro", "NillyClipPro.exe", "NillyClipPro", "NillyClipPro.ico", "nillyclip-pro", "https://nillygraphics.com/product/nillyclip-pro/el/", Color.FromArgb(252, 150, 31)));
            list.Add(Make("nillyzip", "NillyZip Pro", "ZIP · RAR · 7Z", "Πανάλαφρο εργαλείο συμπίεσης & αποσυμπίεσης (WinRAR / 7-Zip alternative)", "NillyZipPro", "NillyZipPro.exe", "NillyZipPro", "NillyZipPro.ico", "nillyzip-pro", "https://nillygraphics.com/", Color.FromArgb(102, 217, 239)));
            list.Add(Make("nillysearch", "NillySearch Pro", "Instant Search", "Αστραπιαία αναζήτηση αρχείων Win32 (0 MB idle RAM)", "NillySearchPro", "NillySearchPro.exe", "NillySearchPro", "NillySearchPro.ico", "nillysearch-pro", "https://nillygraphics.com/", Color.FromArgb(102, 217, 239)));
            list.Add(Make("nillytask", "NillyTask Pro", "Task Manager", "Πανάλαφρος Native Task Manager, Live CPU/RAM Γραφήματα & Ανάσα RAM", "NillyTaskPro", "NillyTaskPro.exe", "NillyTaskPro", "NillyTaskPro.ico", "nillytask-pro", "https://nillygraphics.com/", Color.FromArgb(166, 226, 46)));
            list.Add(Make("nillyfiles", "NillyFiles Pro", "File Explorer", "Πανάλαφρος Native File Explorer με Καρτέλες, Διπλό Παράθυρο & 0 MB Idle RAM", "NillyFilesPro", "NillyFilesPro.exe", "NillyFilesPro", "NillyFilesPro.ico", "nillyfiles-pro", "https://nillygraphics.com/", Color.FromArgb(252, 150, 31)));
            list.Add(Make("nillyuninstall", "NillyUninstall Pro", "Uninstaller & Debloat", "Πανάλαφρος Uninstaller, Ασφαλής Αφαίρεση Win11 Bloat & Leftovers", "NillyUninstallPro", "NillyUninstallPro.exe", "NillyUninstallPro", "NillyUninstallPro.ico", "nillyuninstall-pro", "https://nillygraphics.com/", Color.FromArgb(249, 38, 114)));
            list.Add(Make("nillynet", "NillyNet Pro", "Network & Wi-Fi", "Ζωντανή Κίνηση Δικτύου, TCP/UDP ανά εφαρμογή, Κωδικοί Wi-Fi & DNS", "NillyNetPro", "NillyNetPro.exe", "NillyNetPro", "NillyNetPro.ico", "nillynet-pro", "https://nillygraphics.com/", Color.FromArgb(102, 217, 239)));
            list.Add(Make("nillyfont", "NillyFont Pro", "Fonts & Greek", "Πανάλαφρος Font Manager, Live Δοκιμή & Φίλτρο Ελληνικών", "NillyFontPro", "NillyFontPro.exe", "NillyFontPro", "NillyFontPro.ico", "nillyfont-pro", "https://nillygraphics.com/", Color.FromArgb(166, 226, 46)));
            list.Add(Make("nillyshell", "NillyShell AI", "AI & PowerShell", "Σύγκριση AI μοντέλων σε έως 4 πάνελ και ενσωματωμένο PowerShell.", "NillyShellAI", "NillyShellAI.exe", "NillyShellAI", "NillyShellAI.ico", "nillyshell-ai-downloads", "https://nillygraphics.com/product/nillyshell-ai/el/", Color.FromArgb(252, 150, 31)));
            return list;
        }

        public static string ReadEmbeddedCatalogJson()
        {
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("catalog.json"))
                {
                    if (s == null) return null;
                    using (StreamReader sr = new StreamReader(s, Encoding.UTF8)) return sr.ReadToEnd();
                }
            }
            catch { return null; }
        }

        public static List<SuiteApp> BuildBundledCatalog()
        {
            // Older Windows CI exports this token. The public index does not use it;
            // remove it before the workflow runs package installers in child processes.
            if (string.Equals(Environment.GetEnvironmentVariable("GITHUB_ACTIONS"), "true", StringComparison.OrdinalIgnoreCase))
                Environment.SetEnvironmentVariable("NILLYHUB_CI_RELEASES_TOKEN", null, EnvironmentVariableTarget.Process);
            List<SuiteApp> apps = BuildDefaultCatalog();
            string catalogFile = Path.Combine(Path.GetDirectoryName(typeof(SuiteCatalog).Assembly.Location), "catalog.json");
            string suiteSizeLabel = null;
            if (File.Exists(catalogFile))
            {
                MergeCatalogJson(apps, File.ReadAllText(catalogFile, Encoding.UTF8), DetectSuiteRoot(), ref suiteSizeLabel);
            }
            else
            {
                string embeddedCat = ReadEmbeddedCatalogJson();
                if (!string.IsNullOrEmpty(embeddedCat))
                    MergeCatalogJson(apps, embeddedCat, DetectSuiteRoot(), ref suiteSizeLabel);
            }
            return apps;
        }

        // Dynamically merges new Nilly Suite apps from catalog.json (hosted in nillynp/nillyhub) with strict validation!
        public static bool MergeCatalogJson(List<SuiteApp> apps, string json, string suiteRoot, ref string suiteSizeLabel)
        {
            if (apps == null || string.IsNullOrEmpty(json) || json.Length > 256 * 1024) return false;
            bool addedAny = false;
            try
            {
                Dictionary<string, object> root = MiniJson.Parse(json) as Dictionary<string, object>;
                if (root == null) return false;
                object szObj;
                if (root.TryGetValue("suiteSizeLabel", out szObj))
                {
                    string lbl = szObj as string;
                    if (!string.IsNullOrEmpty(lbl) && lbl.Length <= 24) suiteSizeLabel = lbl;
                }
                object appsObj;
                if (!root.TryGetValue("apps", out appsObj)) return false;
                List<object> list = appsObj as List<object>;
                if (list == null) return false;

                for (int i = 0; i < list.Count; i++)
                {
                    Dictionary<string, object> o = list[i] as Dictionary<string, object>;
                    if (o == null) continue;
                    string id = JStr(o, "id");
                    string name = JStr(o, "name");
                    string tag = JStr(o, "tag") ?? "Nilly Tool";
                    string desc = JStr(o, "desc") ?? name;
                    string folder = JStr(o, "folder");
                    string launch = JStr(o, "launch");
                    string proc = JStr(o, "process") ?? "";
                    string icon = JStr(o, "icon") ?? "";
                    string repo = JStr(o, "repo");
                    string prefix = JStr(o, "prefix");
                    string site = JStr(o, "site") ?? "https://nillygraphics.com/";
                    string accentHex = JStr(o, "accent") ?? "#FC961F";

                    if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(name) || string.IsNullOrEmpty(folder) ||
                        string.IsNullOrEmpty(launch) || string.IsNullOrEmpty(repo) || string.IsNullOrEmpty(prefix))
                        continue;
                    if (!Regex.IsMatch(id, @"^[a-z0-9\-]{2,32}$") ||
                        !Regex.IsMatch(repo, @"^[a-z0-9\-]{3,40}$") ||
                        !Regex.IsMatch(prefix, @"^[A-Za-z0-9\-]{3,40}$") ||
                        !Regex.IsMatch(folder, @"^[A-Za-z0-9_]{3,40}$") ||
                        !Regex.IsMatch(launch, @"^[A-Za-z0-9_\-\.]{3,48}$") ||
                        launch.IndexOf("..", StringComparison.Ordinal) >= 0 ||
                        (icon.Length != 0 && !Regex.IsMatch(icon, @"\A[A-Za-z0-9_-]{1,44}\.ico\z", RegexOptions.IgnoreCase)) ||
                        (proc.Length != 0 && !Regex.IsMatch(proc, @"\A[A-Za-z0-9_-]{1,44}\z")))
                        continue;
                    if (!site.StartsWith("https://nillygraphics.com/", StringComparison.OrdinalIgnoreCase) &&
                        !site.StartsWith("https://github.com/nillynp/", StringComparison.OrdinalIgnoreCase))
                        site = "https://nillygraphics.com/";

                    SuiteApp targetApp = null;
                    for (int k = 0; k < apps.Count; k++)
                        if (apps[k].RepoName.Equals(repo, StringComparison.OrdinalIgnoreCase)) { targetApp = apps[k]; break; }

                    if (targetApp == null)
                    {
                        if (repo == "nillyhub" || apps.Exists(delegate(SuiteApp a)
                        {
                            return a.Id == id || a.FolderName.Equals(folder, StringComparison.OrdinalIgnoreCase);
                        })) continue;
                        targetApp = Make(id, name, tag, desc, folder, launch, proc, icon, repo, site, ParseHexColor(accentHex, Color.FromArgb(102, 217, 239)));
                        if (!string.IsNullOrEmpty(suiteRoot)) RefreshLocalState(targetApp, suiteRoot);
                        apps.Add(targetApp);
                        addedAny = true;
                    }
                    GitHubClient.RegisterDynamicPrefix(repo, prefix);
                    object featured;
                    targetApp.Featured = o.TryGetValue("featured", out featured) && object.Equals(featured, true);
                    ApplyCompareStrings(targetApp,
                        JStr(o, "replaces"), JStr(o, "diskNilly"), JStr(o, "diskWin"),
                        JStr(o, "ramNilly"), JStr(o, "ramWin"), JStr(o, "cpuGpuNilly"), JStr(o, "cpuGpuWin"));
                }
            }
            catch { }
            return addedAny;
        }

        private static void ApplyCompareStrings(SuiteApp a, string rep, string dn, string dw, string rn, string rw, string cn, string cw)
        {
            if (!string.IsNullOrEmpty(rep)) a.Replaces = rep;
            if (!string.IsNullOrEmpty(dn))  a.DiskNilly = dn;
            if (!string.IsNullOrEmpty(dw))  a.DiskWin = dw;
            if (!string.IsNullOrEmpty(rn))  a.RamNilly = rn;
            if (!string.IsNullOrEmpty(rw))  a.RamWin = rw;
            if (!string.IsNullOrEmpty(cn))  a.CpuGpuNilly = cn;
            if (!string.IsNullOrEmpty(cw))  a.CpuGpuWin = cw;
        }

        private static string JStr(Dictionary<string, object> o, string key)
        {
            object v;
            return o.TryGetValue(key, out v) ? (v as string) : null;
        }

        private static Color ParseHexColor(string hex, Color fallback)
        {
            try
            {
                if (!string.IsNullOrEmpty(hex) && hex.Length == 7 && hex[0] == '#')
                {
                    int r = int.Parse(hex.Substring(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    int g = int.Parse(hex.Substring(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    int b = int.Parse(hex.Substring(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    return Color.FromArgb(r, g, b);
                }
            }
            catch { }
            return fallback;
        }

        private static SuiteApp Make(string id, string name, string tag, string desc, string folder, string launch, string proc, string ico, string repo, string site, Color accent)
        {
            SuiteApp a = new SuiteApp();
            a.Id = id; a.DisplayName = name; a.ShortTag = tag; a.Description = desc;
            a.FolderName = folder; a.LaunchFile = launch; a.ProcessName = proc;
            a.IconFile = ico; a.RepoName = repo; a.SiteUrl = site; a.AccentColor = accent;
            return a;
        }

        private static string TryFindInstalledLaunchPath(SuiteApp app, string suiteRoot)
        {
            if (string.IsNullOrEmpty(app.LaunchFile)) return null;

            // 1. Canonical NillySuite install directory (%LOCALAPPDATA%\NillySuite\<Folder>)
            string p1 = Path.Combine(suiteRoot, app.FolderName, app.LaunchFile);
            if (File.Exists(p1)) return p1;

            // 2. Direct %LOCALAPPDATA%\<Folder>
            string p2 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), app.FolderName, app.LaunchFile);
            if (File.Exists(p2)) return p2;

            // 3. Windows Registry HKCU\Software\Classes\Applications\<LaunchFile>\shell\open\command
            try
            {
                string[] keys =
                {
                    @"Software\Classes\Applications\" + app.LaunchFile + @"\shell\open\command",
                    @"Software\Classes\Directory\shell\" + app.FolderName + @"\command"
                };
                foreach (string key in keys)
                {
                    using (RegistryKey rk = Registry.CurrentUser.OpenSubKey(key))
                    {
                        if (rk == null) continue;
                        string cmd = rk.GetValue("") as string;
                        string extracted = ExtractExeFromCommand(cmd);
                        if (!string.IsNullOrEmpty(extracted) &&
                            string.Equals(Path.GetFileName(extracted), app.LaunchFile, StringComparison.OrdinalIgnoreCase) &&
                            File.Exists(extracted)) return extracted;
                    }
                }
            }
            catch { }

            // 4. Sibling folder next to NillyHub's directory (portable suite folder layout)
            try
            {
                string exeDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
                DirectoryInfo parent = Directory.GetParent(exeDir);
                if (parent != null)
                {
                    string sib = Path.Combine(parent.FullName, app.FolderName, app.LaunchFile);
                    if (File.Exists(sib)) return sib;
                }
            }
            catch { }

            // 5. Start Menu "Nilly graphics" & Desktop shortcuts (pure-C# .lnk path scan, zero COM!)
            string fromLnk = FindLaunchFromShortcuts(app);
            if (!string.IsNullOrEmpty(fromLnk) && File.Exists(fromLnk)) return fromLnk;

            return null;
        }

        private static string ExtractExeFromCommand(string cmd)
        {
            if (string.IsNullOrEmpty(cmd)) return null;
            cmd = cmd.Trim();
            if (cmd.StartsWith("\""))
            {
                int end = cmd.IndexOf('"', 1);
                return end > 1 ? cmd.Substring(1, end - 1) : null;
            }
            int sp = cmd.IndexOf(' ');
            return sp > 0 ? cmd.Substring(0, sp) : cmd;
        }

        private static string FindLaunchFromShortcuts(SuiteApp app)
        {
            try
            {
                string[] dirs = new string[]
                {
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Nilly graphics"),
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "NillyGraphics"),
                    Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
                };
                string fileLower = app.LaunchFile.ToLowerInvariant();
                for (int d = 0; d < dirs.Length; d++)
                {
                    if (!Directory.Exists(dirs[d])) continue;
                    string[] lnks = Directory.GetFiles(dirs[d], "*.lnk");
                    for (int i = 0; i < lnks.Length; i++)
                    {
                        string lnkName = Path.GetFileNameWithoutExtension(lnks[i]);
                        if (lnkName.IndexOf(app.DisplayName, StringComparison.OrdinalIgnoreCase) < 0 &&
                            lnkName.IndexOf(app.FolderName, StringComparison.OrdinalIgnoreCase) < 0 &&
                            !(app.Id == "pcmanager" && lnkName.IndexOf("PC Manager", StringComparison.OrdinalIgnoreCase) >= 0))
                            continue;
                        string target = ScanLnkForPath(lnks[i], fileLower);
                        if (!string.IsNullOrEmpty(target) && File.Exists(target)) return target;
                    }
                }
            }
            catch { }
            return null;
        }

        private static string ScanLnkForPath(string lnkPath, string expectedFileLower)
        {
            try
            {
                byte[] raw = File.ReadAllBytes(lnkPath);
                if (raw.Length < 64 || raw.Length > 32768) return null;
                // Check ASCII + BOTH even (offset 0) & odd (offset 1) UTF-16LE alignments inside Windows .lnk binaries!
                string ascii = Encoding.Default.GetString(raw);
                string hit = MatchFilePath(ascii, expectedFileLower);
                if (hit != null) return hit;
                string utf16Even = Encoding.Unicode.GetString(raw, 0, raw.Length - (raw.Length % 2));
                hit = MatchFilePath(utf16Even, expectedFileLower);
                if (hit != null) return hit;
                if (raw.Length > 3)
                {
                    int oddLen = (raw.Length - 1) - ((raw.Length - 1) % 2);
                    string utf16Odd = Encoding.Unicode.GetString(raw, 1, oddLen);
                    hit = MatchFilePath(utf16Odd, expectedFileLower);
                    if (hit != null) return hit;
                }
                return null;
            }
            catch { return null; }
        }

        private static string MatchFilePath(string text, string expectedFileLower)
        {
            int idx = text.IndexOf(expectedFileLower, StringComparison.OrdinalIgnoreCase);
            while (idx >= 3)
            {
                int end = idx + expectedFileLower.Length;
                int start = idx;
                while (start > 0 && text[start - 1] >= 32 && text[start - 1] != '"' && text[start - 1] != '<' && text[start - 1] != '>' && text[start - 1] != '|')
                    start--;
                for (int s = start; s + 2 < end; s++)
                {
                    if (((text[s] >= 'A' && text[s] <= 'Z') || (text[s] >= 'a' && text[s] <= 'z')) && text[s + 1] == ':' && text[s + 2] == '\\')
                    {
                        string cand = text.Substring(s, end - s).Trim();
                        if (File.Exists(cand)) return cand;
                    }
                }
                idx = text.IndexOf(expectedFileLower, end, StringComparison.OrdinalIgnoreCase);
            }
            return null;
        }

        public static void RefreshLocalState(SuiteApp app, string suiteRoot)
        {
            string found = TryFindInstalledLaunchPath(app, suiteRoot);
            if (!string.IsNullOrEmpty(found))
            {
                app.LocalLaunchPath = found;
                app.LocalDir = Path.GetDirectoryName(found);
                app.IsInstalled = true;
            }
            else
            {
                app.LocalDir = Path.Combine(suiteRoot, app.FolderName);
                app.LocalLaunchPath = Path.Combine(app.LocalDir, app.LaunchFile);
                app.IsInstalled = false;
            }

            if (app.IsInstalled)
            {
                try
                {
                    app.LocalExeBytes = new FileInfo(app.LocalLaunchPath).Length;
                    app.LocalVersion = ReadLocalVersion(app);
                }
                catch { }
            }
            else
            {
                app.LocalExeBytes = 0; app.LocalVersion = null;
            }
            ComputeUpdateFlag(app);
        }

        public static string ReadLocalVersion(SuiteApp app)
        {
            if (app == null || !app.IsInstalled || string.IsNullOrEmpty(app.LocalLaunchPath)) return null;
            string recorded = null;
            try
            {
                if (!string.IsNullOrEmpty(app.LocalDir))
                {
                    string vf = Path.Combine(app.LocalDir, ".nilly_version");
                    if (File.Exists(vf))
                    {
                        recorded = GitHubClient.NormalizeVersionTag(File.ReadAllText(vf, Encoding.UTF8).Trim());
                    }
                }
                if (app.LocalLaunchPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(app.LocalLaunchPath))
                {
                    FileVersionInfo fvi = FileVersionInfo.GetVersionInfo(app.LocalLaunchPath);
                    string fv = !string.IsNullOrEmpty(fvi.FileVersion) ? fvi.FileVersion : fvi.ProductVersion;
                    string norm = GitHubClient.NormalizeVersionTag(fv);
                    if (!string.IsNullOrEmpty(norm)) return NewestLocalVersion(recorded, norm);
                }
                else if (string.Equals(app.RepoName, "nilly-pc-manager-tools", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(app.LocalDir))
                {
                    string ps1 = Path.Combine(app.LocalDir, "PCManagerLite.ps1");
                    if (File.Exists(ps1))
                    {
                        using (StreamReader sr = new StreamReader(ps1, Encoding.UTF8))
                        {
                            for (int i = 0; i < 60 && !sr.EndOfStream; i++)
                            {
                                string line = sr.ReadLine();
                                if (line == null) break;
                                Match m = Regex.Match(line, @"\$AppVersion\s*=\s*[""']([0-9]+\.[0-9]+(?:\.[0-9]+)?)[""']");
                                if (m.Success) return NewestLocalVersion(recorded, GitHubClient.NormalizeVersionTag(m.Groups[1].Value));
                            }
                        }
                    }
                }
            }
            catch { }
            return recorded;
        }

        private static string NewestLocalVersion(string recorded, string detected)
        {
            Version a, b;
            return GitHubClient.TryParseTagVersion(recorded, out a) &&
                (!GitHubClient.TryParseTagVersion(detected, out b) || a > b) ? recorded : detected;
        }

        public static void ComputeUpdateFlag(SuiteApp app)
        {
            Version locVer, remVer;
            app.HasUpdate = app.IsInstalled && app.FoundOnGitHub &&
                GitHubClient.TryParseTagVersion(app.LocalVersion, out locVer) &&
                GitHubClient.TryParseTagVersion(app.RemoteVersion, out remVer) && remVer > locVer;
        }

        public static void ApplyReleaseIndex(List<SuiteApp> apps, Dictionary<string, PublicRelease> releases)
        {
            foreach (SuiteApp app in apps)
            {
                PublicRelease release;
                app.FoundOnGitHub = releases.TryGetValue(app.RepoName, out release);
                app.RemoteVersion = app.FoundOnGitHub ? release.Tag : null;
                ComputeUpdateFlag(app);
            }
        }

        private static bool IsTrayUtility(string processName)
        {
            return string.Equals(processName, "NillyQuickSnap", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(processName, "NillyClipPro", StringComparison.OrdinalIgnoreCase);
        }

        private static bool StopProcessesCleanly(string processName)
        {
            Process[] procs = Process.GetProcessesByName(processName);
            if (procs.Length == 0) return false;
            try
            {
                // 1. Graceful WM_CLOSE first so apps (NillyNote, NillyCode, etc.) save their auto-session cleanly!
                for (int i = 0; i < procs.Length; i++)
                {
                    try { procs[i].CloseMainWindow(); } catch { }
                }
                for (int w = 0; w < 15; w++)
                {
                    bool allGone = true;
                    for (int i = 0; i < procs.Length; i++)
                    {
                        try { if (!procs[i].HasExited) { allGone = false; break; } } catch { }
                    }
                    if (allGone) break;
                    Thread.Sleep(100);
                }
                // 2. Force-close any hidden tray / loopback host still alive so file locks release cleanly
                for (int i = 0; i < procs.Length; i++)
                {
                    try
                    {
                        if (!procs[i].HasExited) { procs[i].Kill(); procs[i].WaitForExit(3000); }
                    }
                    catch { }
                }
                Thread.Sleep(250);
            }
            finally
            {
                for (int i = 0; i < procs.Length; i++) try { procs[i].Dispose(); } catch { }
            }
            return true;
        }

        public static void InstallOrUpdate(SuiteApp app, Action<string> onProgress)
        {
            string suiteRoot = DetectSuiteRoot();
            // Stage on the destination volume so the verified files can be moved without extracting twice.
            string temp = Path.Combine(suiteRoot, ".nillyhub-install-" + Guid.NewGuid().ToString("N"));
            string zip = Path.Combine(temp, "portable.zip");
            string files = Path.Combine(temp, "package");
            Directory.CreateDirectory(files);
            bool relaunchTrayAfter = false;
            try
            {
                if (onProgress != null) onProgress("Έλεγχος Release για " + app.DisplayName + "...");
                string tag;
                GitHubClient.DownloadVerifiedRelease(app.RepoName, zip, delegate(string m)
                {
                    if (onProgress != null) onProgress(app.DisplayName + ": " + m);
                }, ReadLocalVersion(app), out tag);
                ExtractZipSmart(zip, files);

                string installerName = "Install_" + Path.GetFileNameWithoutExtension(app.LaunchFile) + ".ps1";
                bool portableLauncher = app.RepoName == "nilly-pc-manager-tools";
                string entryPoint = portableLauncher ? app.LaunchFile : installerName;
                if (!File.Exists(Path.Combine(files, entryPoint)))
                    throw new InvalidDataException("Λείπει το αναμενόμενο αρχείο εκκίνησης από το ZIP.");

                if (!string.IsNullOrEmpty(app.ProcessName))
                {
                    Process[] processes = Process.GetProcessesByName(app.ProcessName);
                    int count = processes.Length;
                    for (int p = 0; p < count; p++) processes[p].Dispose();
                    if (count != 0)
                    {
                        if (onProgress != null) onProgress("Αυτόματο κλείσιμο " + app.DisplayName + " για ενημέρωση...");
                        if(app.RepoName=="nillyshell-ai-downloads")
                            throw new IOException("Κλείσε το NillyShell AI αφού αποθηκεύσεις τα πρόχειρά σου και πάτησε ξανά Ενημέρωση.");
                        bool stopped = StopProcessesCleanly(app.ProcessName);
                        if (stopped && IsTrayUtility(app.ProcessName)) relaunchTrayAfter = true;
                    }
                }
                if (portableLauncher)
                {
                    // PC Manager runs inside powershell.exe (PCManagerLite.ps1) — close it cleanly before swapping its folder!
                    if (onProgress != null) onProgress("Έλεγχος ανοιχτού " + app.DisplayName + "...");
                    try
                    {
                        ProcessStartInfo kpsi = new ProcessStartInfo("powershell.exe",
                            "-NoProfile -ExecutionPolicy Bypass -Command \"Get-CimInstance Win32_Process -Filter \\\"Name='powershell.exe'\\\" | Where-Object { $_.ProcessId -ne $PID -and $_.CommandLine -like '*PCManagerLite.ps1*' } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }\"");
                        kpsi.UseShellExecute = false; kpsi.CreateNoWindow = true;
                        using (Process kp = Process.Start(kpsi)) { if (kp != null) kp.WaitForExit(5000); }
                        Thread.Sleep(250);
                    }
                    catch { }
                }

                string target = Path.Combine(suiteRoot, app.FolderName);
                string backup = target + ".previous-" + Guid.NewGuid().ToString("N").Substring(0, 8);
                if (Directory.Exists(target) && (File.GetAttributes(target) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Ο φάκελος εγκατάστασης παραπέμπει αλλού.");

                bool previousMoved = false;
                bool installing = false;
                try
                {
                    if (Directory.Exists(target))
                    {
                        Exception moveErr = null;
                        for (int m = 0; m < 3; m++)
                        {
                            try { Directory.Move(target, backup); previousMoved = true; moveErr = null; break; }
                            catch (IOException ioEx) { moveErr = ioEx; Thread.Sleep(350); }
                            catch (UnauthorizedAccessException uaEx) { moveErr = uaEx; Thread.Sleep(350); }
                        }
                        if (!previousMoved && moveErr != null)
                            throw new IOException("Ο φάκελος " + app.DisplayName + " χρησιμοποιείται αυτή τη στιγμή. Κλείσε το πρόγραμμα ή τον Explorer στον φάκελο αυτό και ξαναδοκίμασε.");
                    }
                    Directory.Move(files, target);
                    installing = true;
                    if (!portableLauncher)
                    {
                        if (onProgress != null) onProgress("Μεταγλώττιση " + app.DisplayName + "...");
                        string installer = Path.Combine(target, installerName);
                        ProcessStartInfo psi = new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -File \"" + installer + "\" -Silent");
                        psi.WorkingDirectory = target;
                        psi.UseShellExecute = false;
                        psi.CreateNoWindow = true;
                        psi.RedirectStandardError = true;
                        StringBuilder errBuf = new StringBuilder();
                        using (Process process = Process.Start(psi))
                        {
                            if (process == null) throw new InvalidOperationException("Ο installer δεν ξεκίνησε.");
                            process.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e)
                            {
                                if (!string.IsNullOrEmpty(e.Data) && errBuf.Length < 400) errBuf.AppendLine(e.Data);
                            };
                            process.BeginErrorReadLine();
                            if (!process.WaitForExit(90000))
                            {
                                process.Kill();
                                process.WaitForExit();
                                throw new TimeoutException("Ο installer δεν ολοκληρώθηκε έγκαιρα.");
                            }
                            if (process.ExitCode != 0)
                            {
                                string detail = errBuf.ToString().Trim();
                                if (detail.Length > 260) detail = detail.Substring(0, 260);
                                throw new InvalidOperationException("Ο installer δεν επιβεβαίωσε επιτυχία (code " + process.ExitCode + ")." + (detail.Length > 0 ? ("\r\n" + detail) : ""));
                            }
                        }
                    }
                    if (!File.Exists(Path.Combine(target, app.LaunchFile)))
                        throw new FileNotFoundException("Ο installer δεν δημιούργησε το αναμενόμενο αρχείο εκκίνησης.");
                    File.WriteAllText(Path.Combine(target, ".nilly_version"), tag, Encoding.UTF8);

                    // Verified clean install: remove temporary rollback backup so disk stays spotless!
                    if (previousMoved && Directory.Exists(backup))
                        try { Directory.Delete(backup, true); } catch { }

                    // Seamlessly restore background tray utility (NillyQuickSnap / NillyClip Pro) if it was running!
                    if (relaunchTrayAfter)
                    {
                        try
                        {
                            string newLaunch = Path.Combine(target, app.LaunchFile);
                            if (File.Exists(newLaunch))
                                Process.Start(new ProcessStartInfo(newLaunch) { WorkingDirectory = target, UseShellExecute = true });
                        }
                        catch { }
                    }
                }
                catch
                {
                    if (installing && Directory.Exists(target))
                    {
                        for (int r = 0; r < 3; r++)
                        {
                            try { Directory.Delete(target, true); break; } catch { Thread.Sleep(250); }
                        }
                    }
                    if (previousMoved && Directory.Exists(backup) && !Directory.Exists(target))
                    {
                        try { Directory.Move(backup, target); } catch { }
                    }
                    throw;
                }
            }
            finally
            {
                try { Directory.Delete(temp, true); } catch { }
            }
        }

        internal static void ExtractZipSmart(string zipPath, string targetDir)
        {
            using (ZipArchive arch = ZipFile.OpenRead(zipPath))
            {
                string singlePrefix = null;
                bool allSharePrefix = true;
                for (int i = 0; i < arch.Entries.Count; i++)
                {
                    string fn = arch.Entries[i].FullName.Replace('\\', '/');
                    int slash = fn.IndexOf('/');
                    if (slash <= 0) { allSharePrefix = false; break; }
                    string pref = fn.Substring(0, slash + 1);
                    if (singlePrefix == null) singlePrefix = pref;
                    else if (!singlePrefix.Equals(pref, StringComparison.OrdinalIgnoreCase)) { allSharePrefix = false; break; }
                }
                string fullRoot = Path.GetFullPath(targetDir).TrimEnd('\\') + "\\";
                for (int i = 0; i < arch.Entries.Count; i++)
                {
                    ZipArchiveEntry entry = arch.Entries[i];
                    string rel = entry.FullName.Replace('\\', '/');
                    if (allSharePrefix && singlePrefix != null && rel.StartsWith(singlePrefix, StringComparison.OrdinalIgnoreCase))
                        rel = rel.Substring(singlePrefix.Length);
                    if (string.IsNullOrEmpty(rel) || rel.EndsWith("/")) continue;
                    if (rel.IndexOf(':') >= 0) throw new InvalidDataException("Μη έγκυρο όνομα αρχείου ZIP.");
                    string dest = Path.GetFullPath(Path.Combine(targetDir, rel.Replace('/', '\\')));
                    if (!dest.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Μη έγκυρη διαδρομή ZIP.");
                    string parent = Path.GetDirectoryName(dest);
                    if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                    entry.ExtractToFile(dest, true);
                }
            }
        }
    }

    // ========================================================================
    // FLICKER-FREE DOUBLE-BUFFERED FLOW PANEL
    // ========================================================================
    internal sealed class DoubleBufferedFlowPanel : FlowLayoutPanel
    {
        public DoubleBufferedFlowPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
        }
    }

    // ========================================================================
    // ULTRA-MINIMAL SQUARE TILE WITH CACHED ICON & CRISP VECTOR MINI-ICONS
    // ========================================================================
    internal sealed class SquareAppTile : Control
    {
        public readonly SuiteApp App;
        public event Action<SuiteApp> LaunchClicked;
        public event Action<SuiteApp> UpdateClicked;
        public event Action<SuiteApp> FolderClicked;
        public event Action<SuiteApp> SiteClicked;
        public event Action<SuiteApp> InfoClicked;
        public event Action<SuiteApp> UninstallClicked;

        private bool _dark = true;
        private bool _tileHover = false;
        private int _hoverIconIdx = -1; // 0=Open/Install, 1=Update, 2=Folder, 3=Web, 4=Info/Compare
        private Bitmap _iconBmp;
        private string _cachedIconKey;
        private readonly Rectangle[] _btnRects = new Rectangle[5];
        private readonly ToolTip _tip;
        private readonly float _uiScale;
        private int _lastTipZone = -99;
        private const string InstallBadge = "ΕΓΚΑΤΑΣΤΑΣΗ";

        private static readonly Font FontTitle = new Font("Segoe UI", 10.4f, FontStyle.Bold);
        private static readonly Font FontSub = new Font("Segoe UI", 8.6f);
        private static readonly Font FontBadge = new Font("Segoe UI", 7f, FontStyle.Bold);

        public SquareAppTile(SuiteApp app, ToolTip sharedTip, float scale)
        {
            App = app;
            _tip = sharedTip;
            _uiScale = scale;
            Width = Px(196);
            Height = Px(176);
            Margin = new Padding(Px(8));
            TabStop = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            AccessibleName = app.DisplayName;
            AccessibleRole = AccessibleRole.PushButton;

            int btnSz = Px(24);
            int gap = Px(6);
            int totalW = 5 * btnSz + 4 * gap;
            int bx = (Width - totalW) / 2;
            int by = Height - Px(37);
            for (int i = 0; i < 5; i++)
                _btnRects[i] = new Rectangle(bx + i * (btnSz + gap), by, btnSz, btnSz);

            EnsureIconLoaded();
        }

        private int Px(int logical) { return (int)Math.Round(logical * _uiScale); }

        public void RefreshTile(bool dark)
        {
            _dark = dark;
            _lastTipZone = -99;
            AccessibleDescription = FullVersionText() + ". " + TileStatus() + " " +
                (CanUseAction(0) ? (App.IsInstalled ? "Enter για άνοιγμα. " : "Enter για εγκατάσταση. ") : "") +
                "Shift+F10 για ενέργειες.";
            if (_tip != null) _tip.SetToolTip(this, FullVersionText());
            EnsureIconLoaded();
            Invalidate();
        }

        private string FullVersionText()
        {
            string label=App.DisplayName;
            if(App.IsInstalled && !string.IsNullOrEmpty(App.LocalVersion)) label+=" · "+App.LocalVersion;
            if(!string.IsNullOrEmpty(App.RemoteVersion) && (!App.IsInstalled || App.LocalVersion!=App.RemoteVersion))
                label+=" · GitHub "+App.RemoteVersion;
            return label;
        }

        private string AppSubtitle()
        {
            if (App.IsInstalled && App.HasUpdate && !string.IsNullOrEmpty(App.LocalVersion) && !string.IsNullOrEmpty(App.RemoteVersion))
                return App.LocalVersion + " → " + App.RemoteVersion;
            if (App.IsInstalled)
                return !string.IsNullOrEmpty(App.LocalVersion) ? App.LocalVersion + " · " + App.ShortTag : App.ShortTag;
            if (!string.IsNullOrEmpty(App.RemoteVersion)) return App.ShortTag + " · " + App.RemoteVersion;
            return App.FoundOnGitHub ? App.ShortTag + " · GitHub" : App.ShortTag;
        }

        private string TileStatus()
        {
            if (App.Busy) return "Σε εξέλιξη.";
            if (App.IsInstalled) return App.HasUpdate ? "Διαθέσιμη ενημέρωση." : "Εγκατεστημένο.";
            return App.FoundOnGitHub ? "Διαθέσιμο για εγκατάσταση." : "Δεν υπάρχει διαθέσιμη εγκατάσταση.";
        }

        private void EnsureIconLoaded()
        {
            string icoPath = (!string.IsNullOrEmpty(App.LocalDir) && !string.IsNullOrEmpty(App.IconFile))
                ? Path.Combine(App.LocalDir, App.IconFile)
                : "";
            if (string.IsNullOrEmpty(icoPath) || !File.Exists(icoPath))
            {
                string cached = GitHubClient.GetCachedIconPath(SuiteCatalog.DetectSuiteRoot(), App.RepoName);
                if (!string.IsNullOrEmpty(cached) && File.Exists(cached)) icoPath = cached;
            }
            string key = "placeholder:" + App.Id;
            if (!string.IsNullOrEmpty(icoPath) && File.Exists(icoPath))
            {
                try { key = icoPath + "|" + File.GetLastWriteTimeUtc(icoPath).Ticks; }
                catch { key = icoPath; }
            }
            if (_iconBmp != null && string.Equals(_cachedIconKey, key, StringComparison.Ordinal))
                return;

            if (_iconBmp != null) { _iconBmp.Dispose(); _iconBmp = null; }
            if (!key.StartsWith("placeholder:"))
                _iconBmp = IconLoader.LoadCrispIcon(icoPath, Px(56));
            if (_iconBmp == null)
                _iconBmp = IconLoader.DrawPlaceholderIcon(App.Id, App.DisplayName, App.AccentColor, Px(56));
            _cachedIconKey = key;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            Color outerBg = _dark ? Color.FromArgb(20, 21, 25) : Color.FromArgb(248, 249, 250);
            Color cardBg = _dark
                ? (_tileHover ? Color.FromArgb(44, 47, 58) : Color.FromArgb(30, 32, 39))
                : (_tileHover ? Color.FromArgb(255, 255, 255) : Color.FromArgb(252, 253, 254));
            Color border = _tileHover
                ? Color.FromArgb(252, 150, 31)
                : (App.HasUpdate ? Color.FromArgb(180, 110, 26) : (_dark ? Color.FromArgb(59, 64, 78) : Color.FromArgb(218, 224, 232)));
            Color fgTitle = _dark ? Color.FromArgb(242, 244, 247) : Color.FromArgb(26, 29, 33);
            Color fgMuted = _dark ? Color.FromArgb(160, 171, 192) : Color.FromArgb(95, 104, 116);
            Color divCol = _dark ? Color.FromArgb(54, 58, 71) : Color.FromArgb(230, 234, 240);

            g.Clear(outerBg);

            using (GraphicsPath gp = IconLoader.RoundRectF(1f, 1f, Width - 3f, Height - 3f, Px(12)))
            using (SolidBrush br = new SolidBrush(cardBg))
            using (Pen bp = new Pen(border, _tileHover ? 1.6f : 1f))
            {
                g.FillPath(br, gp);
                g.DrawPath(bp, gp);
            }
            if (Focused && ShowFocusCues)
            {
                using (GraphicsPath gp = IconLoader.RoundRectF(3f, 3f, Width - 7f, Height - 7f, Px(10)))
                using (Pen pen = new Pen(Color.FromArgb(252, 150, 31), 2f))
                    g.DrawPath(pen, gp);
            }

            if (App.Busy)
            {
                DrawTinyPill(g, "...", Color.FromArgb(66, 46, 18), Color.FromArgb(252, 150, 31));
            }
            else if (App.IsInstalled && App.HasUpdate)
            {
                DrawTinyPill(g, "ΕΝΗΜΕΡΩΣΗ", Color.FromArgb(70, 42, 14), Color.FromArgb(252, 150, 31));
            }
            else if (App.IsInstalled)
            {
                using (SolidBrush dot = new SolidBrush(Color.FromArgb(166, 226, 46)))
                    g.FillEllipse(dot, Width - Px(19), Px(12), Px(7), Px(7));
            }
            else if (App.FoundOnGitHub)
            {
                DrawTinyPill(g, InstallBadge, Color.FromArgb(22, 48, 60), Color.FromArgb(102, 217, 239));
            }

            if (_iconBmp != null)
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                int iconSize = Px(56);
                g.DrawImage(_iconBmp, (Width - iconSize) / 2, Px(25), iconSize, iconSize);
            }

            Rectangle titleR = new Rectangle(Px(8), Px(83), Width - Px(16), Px(20));
            TextRenderer.DrawText(g, App.DisplayName, FontTitle, titleR, fgTitle,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);

            Rectangle subR = new Rectangle(Px(8), Px(104), Width - Px(16), Px(17));
            Color subCol = App.IsInstalled && App.HasUpdate ? Color.FromArgb(252, 150, 31) : fgMuted;
            TextRenderer.DrawText(g, AppSubtitle(), FontSub, subR, subCol,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);

            using (Pen dp = new Pen(divCol, 1f))
                g.DrawLine(dp, Px(18), Height - Px(46), Width - Px(18), Height - Px(46));

            DrawMiniIconBtn(g, 0, App.IsInstalled ? AkIcon.Play : AkIcon.Download,
                App.IsInstalled ? Color.FromArgb(252, 150, 31) : Color.FromArgb(102, 217, 239));

            DrawMiniIconBtn(g, 1, AkIcon.Refresh,
                App.HasUpdate ? Color.FromArgb(252, 150, 31) : fgMuted);

            DrawMiniIconBtn(g, 2, AkIcon.Folder, fgMuted);
            DrawMiniIconBtn(g, 3, AkIcon.External, fgMuted);
            DrawMiniIconBtn(g, 4, AkIcon.Info, Color.FromArgb(102, 217, 239));
        }

        private void DrawTinyPill(Graphics g, string text, Color bg, Color fg)
        {
            Rectangle r = BadgeBounds(text);
            using (GraphicsPath gp = IconLoader.RoundRectF(r.X, r.Y, r.Width, r.Height, Px(6)))
            using (SolidBrush br = new SolidBrush(bg))
                g.FillPath(br, gp);
            TextRenderer.DrawText(g, text, FontBadge, r, fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        private Rectangle BadgeBounds(string text)
        {
            int width = Math.Max(Px(26), TextRenderer.MeasureText(text, FontBadge).Width + Px(6));
            return new Rectangle(Width - width - Px(10), Px(8), width, Px(16));
        }

        private void DrawMiniIconBtn(Graphics g, int idx, AkIcon icon, Color baseStroke)
        {
            Rectangle r = _btnRects[idx];
            bool enabled = CanUseAction(idx);
            bool hov = enabled && (_hoverIconIdx == idx);
            if (hov)
            {
                using (GraphicsPath gp = IconLoader.RoundRectF(r.X, r.Y, r.Width, r.Height, Px(6)))
                using (SolidBrush hb = new SolidBrush(_dark ? Color.FromArgb(52, 56, 66) : Color.FromArgb(228, 233, 240)))
                    g.FillPath(hb, gp);
            }

            Color col = !enabled
                ? (_dark ? Color.FromArgb(62, 66, 76) : Color.FromArgb(190, 196, 206))
                : (hov ? Color.FromArgb(252, 150, 31) : baseStroke);

            float cx = r.X + r.Width / 2f;
            float cy = r.Y + r.Height / 2f;

            AkDraw.DrawIcon(g, icon, cx, cy, Px(13), col);
        }

        private int HitTestBtn(Point pt)
        {
            for (int i = 0; i < 5; i++) if (_btnRects[i].Contains(pt)) return i;
            return -1;
        }

        private bool CanUseAction(int action)
        {
            if (action == 3 || action == 4) return true; // Read-only actions stay available during an update.
            if (App.Busy) return false;
            if (action == 0) return App.IsInstalled || App.FoundOnGitHub;
            if (action == 1) return App.IsInstalled && App.FoundOnGitHub;
            return action == 2 && App.IsInstalled;
        }

        private bool IsPrimaryHit(Point point)
        {
            // Clicks in the gaps between action icons must not open the app.
            return (App.IsInstalled && point.Y < Height - Px(46)) ||
                (!App.IsInstalled && App.FoundOnGitHub && BadgeBounds(InstallBadge).Contains(point));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int bi = HitTestBtn(e.Location);
            Cursor wanted = CanUseAction(bi >= 0 ? bi : IsPrimaryHit(e.Location) ? 0 : -1) ? Cursors.Hand : Cursors.Default;
            if (Cursor != wanted) Cursor = wanted;
            if (!_tileHover || bi != _hoverIconIdx)
            {
                _tileHover = true;
                _hoverIconIdx = bi;
                Invalidate();
            }
            if (bi != _lastTipZone && _tip != null)
            {
                _lastTipZone = bi;
                if (bi < 0)
                {
                    _tip.SetToolTip(this, FullVersionText());
                }
                else if (!CanUseAction(bi))
                    _tip.SetToolTip(this, App.Busy || bi == 0 ? TileStatus() :
                        bi == 2 ? "Ο φάκελος είναι διαθέσιμος μετά την εγκατάσταση." :
                        "Η ενημέρωση είναι διαθέσιμη για εγκατεστημένες εφαρμογές με έκδοση στο GitHub.");
                else if (bi == 0) _tip.SetToolTip(this, App.IsInstalled ? "Άνοιγμα" : "Εγκατάσταση");
                else if (bi == 1)
                {
                    string vTip = (App.HasUpdate && !string.IsNullOrEmpty(App.LocalVersion) && !string.IsNullOrEmpty(App.RemoteVersion))
                        ? ("Ενημέρωση " + App.LocalVersion + " → " + App.RemoteVersion)
                        : (!string.IsNullOrEmpty(App.LocalVersion) ? ("Ενημερωμένο (" + App.LocalVersion + ") · Επανεγκατάσταση") : (App.HasUpdate ? "Ενημέρωση" : "Update"));
                    _tip.SetToolTip(this, vTip);
                }
                else if (bi == 2) _tip.SetToolTip(this, "Φάκελος");
                else if (bi == 3) _tip.SetToolTip(this, "Σελίδα");
                else if (bi == 4) _tip.SetToolTip(this, "Σύγκριση");
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _tileHover = false; _hoverIconIdx = -1; _lastTipZone = -99;
            if (_tip != null) { _tip.SetToolTip(this, null); _tip.Hide(this); }
            Cursor = Cursors.Default;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                ShowTileContextMenu(e.Location);
                base.OnMouseClick(e);
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            Focus();
            int bi = HitTestBtn(e.Location);
            if (bi >= 0) InvokeAction(bi);
            else if (IsPrimaryHit(e.Location)) InvokeAction(0);
            base.OnMouseClick(e);
        }

        private void InvokeAction(int action)
        {
            if (!CanUseAction(action)) return;
            Action<SuiteApp> callback = action == 0 ? (App.IsInstalled ? LaunchClicked : UpdateClicked) :
                action == 1 ? UpdateClicked : action == 2 ? FolderClicked : action == 3 ? SiteClicked : InfoClicked;
            if (callback != null) callback(App);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Enter || keyData == Keys.Space)
            {
                InvokeAction(0);
                return true;
            }
            if (keyData == (Keys.Shift | Keys.F10) || keyData == Keys.Apps)
            {
                ShowTileContextMenu(new Point(Px(8), Height - Px(8)));
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        private void ShowTileContextMenu(Point loc)
        {
            ContextMenuStrip cms = HubMenuColors.CreateMenu(_dark, FontSub);
            ToolStripMenuItem miRun = new ToolStripMenuItem(App.IsInstalled ? ("▶  Άνοιγμα " + App.DisplayName) : ("↓  Εγκατάσταση " + App.DisplayName + " (0€)"));
            miRun.Enabled = CanUseAction(0);
            miRun.Click += delegate { InvokeAction(0); };
            cms.Items.Add(miRun);

            ToolStripMenuItem miUpd = new ToolStripMenuItem(App.HasUpdate ? "↻  Ενημέρωση από GitHub (Νέα έκδοση!)" : "↻  Έλεγχος / Επανεγκατάσταση από GitHub");
            miUpd.Enabled = CanUseAction(1);
            miUpd.Click += delegate { InvokeAction(1); };
            cms.Items.Add(miUpd);

            ToolStripMenuItem miDir = new ToolStripMenuItem("Άνοιγμα τοπικού φακέλου");
            miDir.Enabled = CanUseAction(2);
            miDir.Click += delegate { InvokeAction(2); };
            cms.Items.Add(miDir);

            ToolStripMenuItem miWeb = new ToolStripMenuItem("Σελίδα nillygraphics.com / GitHub");
            miWeb.Click += delegate { InvokeAction(3); };
            cms.Items.Add(miWeb);

            ToolStripMenuItem miInfo = new ToolStripMenuItem("ⓘ  Σύγκριση με Windows (RAM, Δίσκος, CPU/GPU)");
            miInfo.Click += delegate { InvokeAction(4); };
            cms.Items.Add(miInfo);

            if (App.IsInstalled)
            {
                cms.Items.Add(new ToolStripSeparator());
                ToolStripMenuItem miUn = new ToolStripMenuItem("✕  Απεγκατάσταση " + App.DisplayName + "...");
                miUn.Enabled = !App.Busy;
                miUn.ForeColor = Color.FromArgb(200, 38, 60);
                miUn.Click += delegate { if (UninstallClicked != null) UninstallClicked(App); };
                cms.Items.Add(miUn);
            }
            cms.Closed += delegate { HubMenuColors.ReleaseAfterClose(cms, this, null); };
            cms.Show(this, loc);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _iconBmp != null) { _iconBmp.Dispose(); _iconBmp = null; }
            base.Dispose(disposing);
        }
    }

    // Native modal layout: the body scrolls when the work area is short, but the actions stay visible.
    internal class HubModalDialog : Form
    {
        private readonly float _scale;
        private readonly int _preferredWidth;
        private readonly Panel _viewport, _footer;
        private Func<int, int> _layoutBody;
        private Button[] _buttons;
        private bool _arranging;

        protected readonly Panel Body;

        protected HubModalDialog(string title, bool dark, float scale, int preferredWidth,
            Color background, Color foreground, Color border)
        {
            _scale = scale;
            _preferredWidth = preferredWidth;
            AutoScaleMode = AutoScaleMode.None;
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = background;
            ForeColor = foreground;
            ClientSize = new Size(Px(preferredWidth), Px(320));
            HandleCreated += delegate { Native.SetDarkTitlebar(Handle, dark); };

            _viewport = new Panel { Name = "dialogViewport", Dock = DockStyle.Fill, AutoScroll = true };
            Body = new Panel { Name = "dialogBody", TabStop = false };
            _viewport.Controls.Add(Body);
            _viewport.HandleCreated += delegate { Native.SetDarkScrollbars(_viewport, dark); };
            _footer = new Panel { Name = "dialogFooter", Dock = DockStyle.Bottom };
            _footer.Paint += delegate(object sender, PaintEventArgs args)
            {
                using (Pen pen = new Pen(border)) args.Graphics.DrawLine(pen, 0, 0, _footer.Width, 0);
            };
            Controls.Add(_viewport);
            Controls.Add(_footer);
            ClientSizeChanged += delegate { Arrange(); };
        }

        protected int Px(int logical) { return (int)Math.Round(logical * _scale); }

        protected void SetContent(Func<int, int> layoutBody, params Button[] buttons)
        {
            _layoutBody = layoutBody;
            _buttons = buttons;
            _footer.Controls.AddRange(buttons);
            Arrange();
        }

        protected int WrappedHeight(Control control, int width)
        {
            return TextRenderer.MeasureText(control.Text, control.Font,
                new Size(Math.Max(1, width - control.Padding.Horizontal), int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix).Height
                + control.Padding.Vertical + Px(2);
        }

        protected int PlaceWrapped(Control control, int x, int y, int width, int minimumHeight)
        {
            int height = Math.Max(minimumHeight, WrappedHeight(control, width));
            control.SetBounds(x, y, width, height);
            return y + height;
        }

        protected Button DialogButton(string text, Font font, Color background, Color color, Color border)
        {
            Button button = new Button
            {
                Text = text, UseMnemonic = false, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
                BackColor = background, ForeColor = color, Font = font
            };
            if (border == Color.Transparent) button.FlatAppearance.BorderSize = 0;
            else button.FlatAppearance.BorderColor = border;
            return button;
        }

        protected int ButtonHeight(Button button, int width)
        {
            return Math.Max(Px(32), WrappedHeight(button, width - Px(14)) + Px(10));
        }

        protected int ButtonWidth(Button button)
        {
            int textWidth = TextRenderer.MeasureText(button.Text, button.Font, Size.Empty,
                TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
            return Math.Max(Px(76), textWidth + Px(22));
        }

        private int ArrangeActions(int clientWidth)
        {
            bool compact = clientWidth < Px(350);
            int pad = Px(compact ? 12 : 16), gap = Px(compact ? 6 : 8);
            int available = Math.Max(1, clientWidth - 2 * pad);
            int y = Px(10), start = 0;
            while (start < _buttons.Length)
            {
                int used = 0, rowHeight = 0, end = start;
                while (end < _buttons.Length)
                {
                    Button button = _buttons[end];
                    int width = Math.Min(available, ButtonWidth(button));
                    if (end > start && used + gap + width > available) break;
                    if (end > start) used += gap;
                    used += width;
                    button.Width = width;
                    rowHeight = Math.Max(rowHeight, ButtonHeight(button, width));
                    end++;
                }
                int x = clientWidth - pad - used;
                for (int i = start; i < end; i++)
                {
                    Button button = _buttons[i];
                    button.SetBounds(x, y, button.Width, rowHeight);
                    x += button.Width + gap;
                }
                y += rowHeight + gap;
                start = end;
            }
            return y + Px(2);
        }

        private void Arrange()
        {
            if (_arranging || _layoutBody == null || ClientSize.Width <= 0) return;
            _arranging = true;
            _viewport.SuspendLayout();
            try
            {
                _footer.Height = ArrangeActions(ClientSize.Width);
                // Reserve the vertical gutter even when content fits, so wrapping does not oscillate.
                int bodyWidth = Math.Max(1, ClientSize.Width - SystemInformation.VerticalScrollBarWidth);
                Body.Width = bodyWidth;
                Body.Height = _layoutBody(bodyWidth);
                _viewport.AutoScrollMinSize = new Size(0, Body.Height);
            }
            finally
            {
                _viewport.ResumeLayout(true);
                _arranging = false;
            }
        }

        internal void FitToWorkArea(Size workArea)
        {
            Size chrome = SizeFromClientSize(Size.Empty);
            int width = Math.Max(1, Math.Min(Px(_preferredWidth), workArea.Width - chrome.Width - Px(24)));
            int maxHeight = Math.Max(1, workArea.Height - chrome.Height - Px(24));
            ClientSize = new Size(width, Math.Min(ClientSize.Height, maxHeight));
            Arrange();
            ClientSize = new Size(width, Math.Min(maxHeight, _footer.Height + Body.Height));
        }

        protected override void OnLoad(EventArgs e)
        {
            FitToWorkArea(Screen.FromControl(Owner ?? this).WorkingArea.Size);
            if (Owner != null && StartPosition == FormStartPosition.CenterParent) CenterToParent();
            if (CancelButton is Control) ActiveControl = (Control)CancelButton;
            base.OnLoad(e);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (_viewport.VerticalScroll.Visible && (keyData == Keys.PageDown || keyData == Keys.PageUp))
            {
                int step = Math.Max(1, _viewport.ClientSize.Height - Px(20));
                int y = -_viewport.AutoScrollPosition.Y + (keyData == Keys.PageDown ? step : -step);
                _viewport.AutoScrollPosition = new Point(0, Math.Max(0, y));
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }

    // ========================================================================
    // APP RESOURCE COMPARISON DIALOG (ⓘ Nilly Suite vs Windows / Heavy Apps)
    // ========================================================================
    // Optional identity only. No account data is attached to downloads or AI requests.
    internal static class SuitePreferences
    {
        internal static bool Theme(ref string owner,bool? save,bool fallback)
        {
            if (!save.HasValue) owner="";
            try {
                string root=Directory.CreateDirectory(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NillyHub")).FullName;
                using(var guard=new FileStream(Path.Combine(root,"shell.lock"),FileMode.OpenOrCreate,FileAccess.Read,FileShare.Read))
                {
                    long slot=System.Diagnostics.Process.GetCurrentProcess().Id;
                    guard.Lock(slot,1);
                    string scope;
                    if (HubIdentity.Load(out scope)=="" || scope=="") return fallback;
                    string path=Path.Combine(root,"profiles",scope,"suite.theme");
                    if (!save.HasValue) {
                        owner=scope;
                        if (!File.Exists(path)) return fallback;
                        string value=File.ReadAllText(path,Encoding.ASCII).Trim();
                        return value=="light" ? false : value=="dark" ? true : fallback;
                    }
                    if (scope!=owner) return fallback;
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllText(path,save.Value?"dark":"light",Encoding.ASCII);
                    return save.Value;
                }
            } catch(IOException) { return fallback; }
              catch(UnauthorizedAccessException) { return fallback; }
        }
    }

    internal static class HubIdentity
    {
        private static string SessionFile
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NillyHub","account.dpapi"); }
        }
        public static bool Remembered { get { return File.Exists(SessionFile); } }
        public static long SessionStamp
        {
            get
            {
                try { return File.Exists(SessionFile) ? File.GetLastWriteTimeUtc(SessionFile).Ticks : 0L; }
                catch { return 0L; }
            }
        }
        public static void Forget()
        {
            if (!Remembered) return;
            try
            {
                long len = new FileInfo(SessionFile).Length;
                if (len > 0 && len <= 4096)
                {
                    using (var fs = new FileStream(SessionFile, FileMode.Open, FileAccess.Write, FileShare.None))
                    {
                        byte[] zeros = new byte[len];
                        fs.Write(zeros, 0, zeros.Length);
                        fs.Flush();
                    }
                }
            }
            catch { }
            try { if (File.Exists(SessionFile)) File.Delete(SessionFile); } catch { }
        }
        public static void Remember(string token,string scope)
        {
            if (!Regex.IsMatch(token,@"\A[a-f0-9]{64}\z") || !Regex.IsMatch(scope,@"\A[a-f0-9]{64}\z")) throw new InvalidDataException();
            byte[] plain=Encoding.ASCII.GetBytes(token+"|"+scope+"|"+DateTime.UtcNow.AddDays(14).AddMinutes(-1).Ticks);
            byte[] data;
            try { data=ProtectedData.Protect(plain,null,DataProtectionScope.CurrentUser); }
            finally { Array.Clear(plain,0,plain.Length); }
            Directory.CreateDirectory(Path.GetDirectoryName(SessionFile));
            var temp=SessionFile+"."+Guid.NewGuid().ToString("N");
            try { File.WriteAllBytes(temp,data); if(Remembered) File.Replace(temp,SessionFile,null); else File.Move(temp,SessionFile); }
            finally { Array.Clear(data,0,data.Length); if(File.Exists(temp)) File.Delete(temp); }
        }
        public static string Load() { string scope; return Load(out scope); }
        public static string Load(out string scope)
        {
            scope="";
            if (!Remembered) return "";
            try
            {
                if (new FileInfo(SessionFile).Length>4096) return "";
                byte[] cipher=File.ReadAllBytes(SessionFile);
                byte[] plain=ProtectedData.Unprotect(cipher,null,DataProtectionScope.CurrentUser);
                string[] parts;
                try { parts=Encoding.ASCII.GetString(plain).Split('|'); }
                finally { Array.Clear(plain,0,plain.Length); }
                long ticks;
                if (parts.Length==3 && Regex.IsMatch(parts[0],@"\A[a-f0-9]{64}\z") &&
                    Regex.IsMatch(parts[1],@"\A[a-f0-9]{64}\z") && long.TryParse(parts[2],out ticks) &&
                    ticks>DateTime.UtcNow.Ticks && ticks<=DateTime.MaxValue.Ticks) { scope=parts[1]; return parts[0]; }
            }
            catch (CryptographicException) { }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return "";
        }

        public static Dictionary<string, object> Post(string action, Dictionary<string,string> data)
        {
            GitHubClient.ConfigureTls();
            var req=(HttpWebRequest)WebRequest.Create("https://nillygraphics.com/wp-json/nillyhub/v1/"+action);
            req.Method="POST"; req.AllowAutoRedirect=false; req.UseDefaultCredentials=false;
            req.Timeout=req.ReadWriteTimeout=15000;
            req.ContentType="application/json; charset=utf-8";
            req.UserAgent="NillyHub/"+Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
            req.CachePolicy=new RequestCachePolicy(RequestCacheLevel.NoCacheNoStore);
            byte[] payload=Encoding.UTF8.GetBytes(MiniJson.SerializeStringMap(data));
            req.ContentLength=payload.Length;
            try
            {
                using (var stream=req.GetRequestStream()) stream.Write(payload,0,payload.Length);
            }
            finally { Array.Clear(payload,0,payload.Length); }
            HttpWebResponse response;
            try { response=(HttpWebResponse)req.GetResponse(); }
            catch(WebException ex)
            {
                response=ex.Response as HttpWebResponse;
                if (response==null) throw;
            }
            using(response)
            using(var reader=new StreamReader(response.GetResponseStream(),Encoding.UTF8))
            {
                if (!response.ContentType.StartsWith("application/json",StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException();
                var chars=new char[4097];
                int n=reader.ReadBlock(chars,0,chars.Length);
                if (n==chars.Length) throw new InvalidDataException();
                var row=MiniJson.Parse(new string(chars,0,n)) as Dictionary<string,object>;
                if(row==null || !row.ContainsKey("status") || (response.StatusCode!=HttpStatusCode.OK && (string)row["status"]=="signed_in"))
                    throw new InvalidDataException();
                return row;
            }
        }
    }

    internal sealed class ConsentBox : CheckBox
    {
        public Color Ink;
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            int s=(int)(Font.Size*1.22f), y=(Height-s)/2;
            Color orange=Color.FromArgb(252,150,31);
            using(var path=IconLoader.RoundRectF(1,y,s,s,s*.25f))
            using(var pen=new Pen(Checked || Focused?orange:Ink,Focused?2:1))
            using(var brush=new SolidBrush(orange))
            {
                if(Checked) g.FillPath(brush,path);
                g.DrawPath(pen,path);
                if(Checked) AkDraw.DrawIcon(g,AkIcon.Check,s*.5f+1,Height*.5f,s*.70f,Color.Black);
            }
            TextRenderer.DrawText(g,Text,Font,new Rectangle(s+9,0,Width-s-9,Height),ForeColor,
                TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding);
        }
    }

    internal sealed class AccountDialog : Form
    {
        private readonly TextBox input;
        private readonly Label heading,notice,status,caption;
        private readonly AkButton submit,change,loginTab,signupTab,close,google;
        private string browserProof="";
        private bool googleReady;
        private readonly ConsentBox accept;
        private readonly LinkLabel terms,logoutAll,adminAccounts,adminReviews;
        private readonly Action<string,string> save;
        private readonly Func<string,Dictionary<string,string>,Dictionary<string,object>> post;
        private string token,email="",challenge="",role="";
        private bool signup,pending,googleChecked;
        private string registration="";
        private readonly float scale;
        private readonly bool dark;
        private readonly Color ink,muted,edge,well,accent;
        private readonly Font strong,regular,large,small,badgeFont;
        private readonly Bitmap logo;
        private Rectangle field,rail;
        private int Px(int units){return (int)Math.Round(units*scale);}
        private Label LabelFor(Font font,Color color)
        {
            var label=new Label{Font=font,ForeColor=color,BackColor=BackColor,UseMnemonic=false,
                TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
            Controls.Add(label);return label;
        }
        private AkButton ButtonFor(string text, AkKind kind, AkIcon icon)
        {
            var b=new AkButton {Text=text,Kind=kind,Dark=dark,Font=strong,Radius=Px(10),Icon=icon,
                BackColor=BackColor,VisualScale=scale};
            Controls.Add(b);return b;
        }
        public AccountDialog(bool dark,float requestedScale,string stored,Action<string,string> saveSession,
            Func<string,Dictionary<string,string>,Dictionary<string,object>> transport)
        {
            var area=Screen.FromPoint(Cursor.Position).WorkingArea;
            scale=Math.Min(requestedScale,Math.Min((area.Height-24)/646f,(area.Width-24)/458f));
            this.dark=dark;token=stored;save=saveSession;post=transport;
            AutoScaleMode=AutoScaleMode.None;
            FormBorderStyle=FormBorderStyle.None;
            StartPosition=FormStartPosition.CenterParent;ShowInTaskbar=false;
            Text="Nilly Graphics · Λογαριασμός";
            DoubleBuffered=true;
            BackColor=dark?Color.FromArgb(26,28,33):Color.White;
            ink=dark?Color.FromArgb(247,248,251):Color.FromArgb(21,24,31);
            muted=dark?Color.FromArgb(178,184,197):Color.FromArgb(82,90,105);
            edge=dark?Color.FromArgb(63,68,79):Color.FromArgb(203,209,221);
            well=dark?Color.FromArgb(16,18,22):Color.FromArgb(244,246,250);
            accent=dark?Color.FromArgb(255,168,62):Color.FromArgb(153,76,0);
            strong=new Font("Segoe UI",Px(14),FontStyle.Bold,GraphicsUnit.Pixel);
            regular=new Font("Segoe UI",Px(15),FontStyle.Regular,GraphicsUnit.Pixel);
            small=new Font("Segoe UI",Px(13),FontStyle.Regular,GraphicsUnit.Pixel);
            large=new Font("Segoe UI",Px(25),FontStyle.Bold,GraphicsUnit.Pixel);
            badgeFont=new Font("Segoe UI",Px(11),FontStyle.Bold,GraphicsUnit.Pixel);
            logo=IconLoader.LoadEmbeddedResourceIcon("NillyHub.ico",Px(32));
            ClientSize=new Size(Px(458),Px(540));
            int x=Px(30),w=ClientSize.Width-2*x;
            close=ButtonFor("",AkKind.Ghost,AkIcon.Close);
            close.AccessibleName="Κλείσιμο";close.DialogResult=DialogResult.Cancel;
            close.SetBounds(ClientSize.Width-Px(58),Px(18),Px(36),Px(36));
            close.TabIndex=9;
            CancelButton=close;
            loginTab=ButtonFor("Σύνδεση",AkKind.Ghost,AkIcon.None);
            signupTab=ButtonFor("Εγγραφή",AkKind.Ghost,AkIcon.None);
            rail=new Rectangle(x,Px(79),w,Px(48));
            int half=(w-Px(10))/2;
            loginTab.SetBounds(x+Px(4),rail.Y+Px(4),half,Px(40));
            signupTab.SetBounds(rail.Right-Px(4)-half,rail.Y+Px(4),half,Px(40));
            loginTab.TabIndex=0; signupTab.TabIndex=1;
            loginTab.BackColor=signupTab.BackColor=well;
            loginTab.Click+=delegate{SwitchMode(false);};
            signupTab.Click+=delegate{SwitchMode(true);};
            heading=LabelFor(large,ink);
            notice=LabelFor(regular,muted);
            caption=LabelFor(strong,ink);
            status=LabelFor(small,muted);
            input=new TextBox {Font=regular,BorderStyle=BorderStyle.None,ForeColor=ink,BackColor=well,TabIndex=2};
            input.Enter+=delegate {Invalidate(field);};
            input.Leave+=delegate {Invalidate(field);};
            input.TextChanged+=delegate{if(!pending) ClearWarning();};
            accept=new ConsentBox {Text="Αποδέχομαι τους όρους χρήσης",Ink=muted,BackColor=BackColor,
                ForeColor=ink,Font=regular,TabIndex=3,Cursor=Cursors.Hand};
            accept.CheckedChanged+=delegate{ClearWarning();accept.Invalidate();};
            terms=new LinkLabel {Text="Όροι χρήσης και απόρρητο ↗",Font=small,TabIndex=6,
                LinkColor=muted,ActiveLinkColor=accent,TextAlign=ContentAlignment.MiddleCenter,LinkBehavior=LinkBehavior.HoverUnderline};
            terms.LinkClicked+=delegate {MainForm.OpenTerms();};
            logoutAll=new LinkLabel {Text="Αποσύνδεση από όλες τις συσκευές",Font=small,TabIndex=7,Visible=false,
                LinkColor=muted,ActiveLinkColor=accent,TextAlign=ContentAlignment.MiddleCenter,LinkBehavior=LinkBehavior.HoverUnderline};
            logoutAll.LinkClicked+=delegate { if(!pending && token.Length>0) Request("logout-all"); };
            adminAccounts=new LinkLabel {Text="Διαχείριση λογαριασμών ↗",Font=small,TabIndex=8,Visible=false,
                LinkColor=accent,ActiveLinkColor=ink,TextAlign=ContentAlignment.MiddleCenter,LinkBehavior=LinkBehavior.HoverUnderline};
            adminAccounts.LinkClicked+=delegate { try { Process.Start(new ProcessStartInfo("https://nillygraphics.com/wp-admin/users.php?page=nillyhub-accounts"){UseShellExecute=true}); } catch { } };
            adminReviews=new LinkLabel {Text="Κριτικές πελατών ↗",Font=small,TabIndex=8,Visible=false,
                LinkColor=accent,ActiveLinkColor=ink,TextAlign=ContentAlignment.MiddleCenter,LinkBehavior=LinkBehavior.HoverUnderline};
            adminReviews.LinkClicked+=delegate { try { Process.Start(new ProcessStartInfo("https://nillygraphics.com/wp-admin/admin.php?page=nilly-purchase-reviews"){UseShellExecute=true}); } catch { } };
            Controls.AddRange(new Control[]{input,accept,terms,logoutAll,adminAccounts,adminReviews});
            submit=ButtonFor("",AkKind.Primary,AkIcon.None);submit.TabIndex=4;
            change=ButtonFor("",AkKind.Ghost,AkIcon.ChevLeft);change.TabIndex=5;
            google=ButtonFor("Συνέχεια με Google",AkKind.Secondary,AkIcon.Google);
            google.AccessibleName="Συνέχεια με Google στο πρόγραμμα περιήγησης";
            google.TabIndex=2;
            google.Click+=delegate {
                if(signup&&!accept.Checked){Warning("Για εγγραφή χρειάζεται αποδοχή των όρων.");return;}
                email=input.Text.Trim(); Request("google-start");
            };
            submit.Click+=delegate { Submit(); };
            change.Click+=delegate {
                if(pending)return;
                if(token.Length>0){ Request("session");return; }
                challenge=browserProof="";Render("");
            };
            AcceptButton=submit;
            Shown+=delegate {
                if(token.Length>0) Request("session");
                else { input.Focus(); ProbeGoogle(); }
            };
            Render("");
        }
        private void ProbeGoogle()
        {
            if(googleChecked) return;
            googleChecked=true;
            ThreadPool.QueueUserWorkItem(delegate {
                try {
                    var result=post("google-status",new Dictionary<string,string>());
                    if((string)result["status"]=="ready")BeginInvoke(new Action(delegate {
                        if(IsDisposed||Disposing)return;
                        googleReady=true;
                        if(!pending && token=="" && challenge=="" && registration==""){email=input.Text;Render("");input.SelectionStart=input.TextLength;}
                    }));
                } catch { }
            });
        }
        private void SwitchMode(bool create)
        {
            if(pending || signup==create) return;
            email=input.Text.Trim(); signup=create; accept.Checked=false; Render("");
        }
        private void ClearWarning()
        {
            if(status.ForeColor==accent){ status.Text=registration!=""?"Η επιβεβαίωση ισχύει για 3 λεπτά.":signup&&challenge==""?googleReady?"Για την εγγραφή χρειάζεται επιβεβαίωση.":"Θα λάβεις έναν κωδικό επιβεβαίωσης στο email σου.":""; status.ForeColor=muted; }
        }
        private void Warning(string text) { status.Text=text; status.ForeColor=accent; }
        private void Render(string message)
        {
            bool member=token!="", verify=challenge!="";
            bool consent=registration!="";
            bool tabs=!member&&!verify&&!consent;
            input.Visible=caption.Visible=!consent;
            bool browser=browserProof!="";
            int x=Px(30),w=ClientSize.Width-2*x;
            loginTab.Visible=signupTab.Visible=tabs;
            loginTab.Active=!signup;signupTab.Active=signup;
            loginTab.Invalidate();signupTab.Invalidate();
            heading.Text=consent?"Ολοκλήρωση εγγραφής":member?"Ο λογαριασμός μου":browser?"Σύνδεση με Google":verify?"Έλεγξε το email σου":signup?"Δημιουργία λογαριασμού":"Καλώς ήρθες";
            int top=tabs?151:86;
            heading.SetBounds(x,Px(top),w,Px(38));
            bool isAdmin=member && role=="admin";
            notice.Text=consent?"Η ταυτότητά σου επιβεβαιώθηκε. Αποδέξου τους όρους για να δημιουργήσεις λογαριασμό και να συνδεθείς.":member?("Nilly Graphics  /  NillyHub"+(isAdmin?"  ·  Διαχειριστής":"")):browser?"Ολοκλήρωσε τη σύνδεση στον browser και γράψε εδώ τον κωδικό που εμφανίζεται στο nillygraphics.com.":verify?"Στείλαμε έναν κωδικό στο "+email:
                googleReady?(signup?"Δημιούργησε δωρεάν λογαριασμό με το email σου ή με Google.":"Συνδέσου με κωδικό μίας χρήσης στο email σου ή με τον λογαριασμό σου Google."):
                signup?"Με το email σου δημιουργείς δωρεάν λογαριασμό Nilly Graphics.":"Συνδέσου με τον λογαριασμό Nilly Graphics μέσω email, χωρίς κωδικό πρόσβασης.";
            int noticeHeight=consent?68:verify?68:member?32:50;
            notice.SetBounds(x,Px(top+42),w,Px(noticeHeight));
            int labelTop=top+noticeHeight+58;
            caption.Text=member?"Email λογαριασμού":verify?"Κωδικός επιβεβαίωσης":"Διεύθυνση email";
            caption.SetBounds(x,Px(labelTop),w,Px(22));
            field=new Rectangle(x,Px(labelTop+30),w,Px(50));
            input.SetBounds(x+Px(44),field.Y+(field.Height-input.PreferredHeight)/2,w-Px(60),input.PreferredHeight);
            input.ReadOnly=member;
            input.MaxLength=verify?8:100;
            input.Text=verify?"":email;
            input.AccessibleName=caption.Text;
            if(!member) Native.SetCueBanner(input,verify?"8 ψηφία":"name@example.com");
            if(consent) field=Rectangle.Empty;
            int y=consent?labelTop:labelTop+90;
            accept.Visible=consent||(tabs&&signup);
            if(consent||(tabs&&signup)){accept.SetBounds(x,Px(y),w,Px(28));y+=36;}
            submit.Text=consent?"Εγγραφή και σύνδεση":member?"Αποσύνδεση":verify?"Επιβεβαίωση κωδικού":"Συνέχεια με email";
            submit.Icon=member?AkIcon.Unlock:AkIcon.None;
            submit.Kind=member?AkKind.Secondary:AkKind.Primary;
            submit.SetBounds(x,Px(y+9),w,Px(48));
            y+=65;
            google.Visible=tabs&&googleReady;
            if(tabs&&googleReady){google.SetBounds(x,Px(y+25),w,Px(48));y+=80;}
            status.TextAlign=ContentAlignment.MiddleCenter;
            status.ForeColor=muted;
            status.Text=message.Length>0?message:member?"":verify?"Ο κωδικός ισχύει για 10 λεπτά.":signup?googleReady?"Για την εγγραφή χρειάζεται επιβεβαίωση.":"Θα λάβεις έναν κωδικό επιβεβαίωσης στο email σου.":"Συνδέσου μία φορά εδώ ή σε οποιαδήποτε εφαρμογή — ισχύει αυτόματα σε όλη τη Nilly Suite.";
            int statusH=Math.Max(Px(46),TextRenderer.MeasureText(status.Text.Length>0?status.Text:" ",small,new Size(Math.Max(1,w),int.MaxValue),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height+Px(12));
            status.SetBounds(x,Px(y),w,statusH);
            int curY=Px(y)+statusH+Px(8);
            bool showTerms=tabs||consent;
            terms.Visible=showTerms;
            if(showTerms){ terms.SetBounds(x,curY,w,Px(26)); curY+=Px(32); }
            bool showChange=!tabs&&!consent;
            change.Visible=showChange;
            change.Text=member?"Ανανέωση στοιχείων":browser?"Επιστροφή":"Αλλαγή email";
            change.Icon=member?AkIcon.Refresh:AkIcon.ChevLeft;
            if(showChange){ change.SetBounds(x,curY,w,Px(36)); curY+=Px(42); }
            logoutAll.Visible=member;
            if(member){ logoutAll.SetBounds(x,curY,w,Px(24)); curY+=Px(28); }
            adminAccounts.Visible=adminReviews.Visible=isAdmin;
            if(isAdmin)
            {
                int halfW=(w-Px(8))/2;
                adminAccounts.SetBounds(x,curY+Px(2),halfW,Px(24));
                adminReviews.SetBounds(x+halfW+Px(8),curY+Px(2),w-halfW-Px(8),Px(24));
                curY+=Px(30);
            }
            int old=Height;
            Height=curY+Px(16);
            if(Visible && Owner!=null) { var area=Screen.FromControl(Owner).WorkingArea; Top=Math.Max(area.Top,Math.Min(area.Bottom-Height,Top+(old-Height)/2)); }
            using(var path=IconLoader.RoundRectF(0,0,Width,Height,Px(20))) { var prev=Region; Region=new Region(path); if(prev!=null) prev.Dispose(); }
            if(!member && !consent && IsHandleCreated){input.Focus();input.SelectAll();}
            Invalidate(true);
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if(field.Contains(e.Location))input.Focus();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var outer=IconLoader.RoundRectF(1,1,Width-2,Height-2,Px(20)))
            using(var p=new Pen(edge)){g.DrawPath(p,outer);g.DrawLine(p,Px(24),Px(66),Width-Px(24),Px(66));}
            if(google.Visible) {
                int cy=google.Top-Px(16), cx=ClientSize.Width/2;
                using(var divider=new Pen(edge)) {
                    g.DrawLine(divider,google.Left,cy,cx-Px(20),cy);
                    g.DrawLine(divider,cx+Px(20),cy,google.Right,cy);
                }
                TextRenderer.DrawText(g,"ή",small,new Rectangle(cx-Px(16),cy-Px(12),Px(32),Px(24)),muted,TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter);
            }
            if(logo!=null)g.DrawImage(logo,Px(29),Px(21),Px(32),Px(32));
            TextRenderer.DrawText(g,"Nilly Graphics",strong,new Rectangle(Px(68),Px(18),Px(165),Px(36)),ink,TextFormatFlags.VerticalCenter|TextFormatFlags.Left);
            if(token!="" && role=="admin")
            {
                Rectangle br=new Rectangle(Width-Px(168),Px(24),Px(102),Px(24));
                using(var pill=IconLoader.RoundRectF(br.X,br.Y,br.Width,br.Height,Px(12)))
                using(var fill=new SolidBrush(dark?Color.FromArgb(62,40,14):Color.FromArgb(255,241,222)))
                using(var borderPen=new Pen(accent,1f))
                {
                    g.FillPath(fill,pill); g.DrawPath(borderPen,pill);
                }
                TextRenderer.DrawText(g,"ΔΙΑΧΕΙΡΙΣΤΗΣ",badgeFont,br,accent,TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.NoPrefix);
            }
            if(registration!="")return;
            using(var bg=new SolidBrush(well))
            using(var line=new Pen(input.Focused&&!input.ReadOnly?accent:edge,Math.Max(1f,scale)))
            using(var outline=IconLoader.RoundRectF(field.X,field.Y,field.Width-1,field.Height-1,Px(11)))
            {
                if(loginTab.Visible)using(var track=IconLoader.RoundRectF(rail.X,rail.Y,rail.Width,rail.Height,Px(12)))g.FillPath(bg,track);
                g.FillPath(bg,outline);g.DrawPath(line,outline);
                if(challenge.Length>0)AkDraw.DrawIcon(g,AkIcon.Lock,field.Left+Px(23),field.Top+Px(25),Px(16),muted);
                else using(var p=new Pen(muted,1.35f*scale))
                {
                    int x=field.Left+Px(15),y=field.Top+Px(19);
                    using(var rect=IconLoader.RoundRectF(x,y,Px(17),Px(12),Px(2)))g.DrawPath(p,rect);
                    g.DrawLines(p,new[]{new Point(x,y+1),new Point(x+Px(8),y+Px(7)),new Point(x+Px(17),y+1)});
                }
            }
        }
        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if(disposing && strong!=null){strong.Dispose();regular.Dispose();large.Dispose();small.Dispose();badgeFont.Dispose();if(logo!=null)logo.Dispose();}
        }

        private void Submit()
        {
            if (pending) return;
            if (token.Length!=0) { Request("logout"); return; }
            if (registration!="") {
                if(!accept.Checked) { Warning("Για εγγραφή χρειάζεται αποδοχή των όρων."); return; }
                Request("complete-signup"); return;
            }
            if (challenge.Length>0)
            {
                if (!Regex.IsMatch(input.Text,@"\A[0-9]{8}\z")) { Warning("Χρειάζονται 8 ψηφία."); return; }
                Request(browserProof==""?"verify":"google-exchange"); return;
            }
            email=input.Text.Trim();
            if (!Regex.IsMatch(email,@"\A[^\s@]+@[^\s@]+\.[^\s@]+\z")) { Warning("Συμπλήρωσε έγκυρο email."); return; }
            if (signup&&!accept.Checked) { Warning("Για εγγραφή χρειάζεται αποδοχή των όρων."); return; }
            Request("request");
        }

        private void Request(string action)
        {
            if(pending) return;
            pending=true;
            google.Enabled=loginTab.Enabled=signupTab.Enabled=submit.Enabled=change.Enabled=input.Enabled=accept.Enabled=logoutAll.Enabled=false;
            status.ForeColor=muted; status.Text="Σύνδεση με nillygraphics.com…";
            {
                var fields=new Dictionary<string,string>();
                if(action=="logout" || action=="logout-all" || action=="session") fields["token"]=token;
                else if (action=="complete-signup") {
                    fields["ticket"]=registration;
                    fields["terms"]="accepted";
                }
                else
                {
                    if(action=="google-exchange"){fields["proof"]=browserProof;fields["challenge"]=challenge;fields["code"]=input.Text;}
                    if(!action.StartsWith("google-"))fields["email"]=email;
                    fields["mode"]=signup?"signup":"login";
                    if(signup && accept.Checked) fields["terms"]="accepted";
                    if(action=="verify") { fields["challenge"]=challenge; fields["code"]=input.Text; }
                }
                ThreadPool.QueueUserWorkItem(delegate {
                    Dictionary<string,object> reply=null;
                    try { reply=post(action,fields); } catch { }
                    try { BeginInvoke(new Action(delegate { Complete(action,reply); })); }
                    catch(InvalidOperationException) { }
                });
            }
        }
        private void Complete(string action,Dictionary<string,object> answer)
        {
            try
            {
                if(answer==null)throw new IOException();
                if(IsDisposed || Disposing) return;
                switch((string)answer["status"])
                {
                    case "disabled": googleReady=false; Render("Η σύνδεση Google δεν είναι διαθέσιμη. Χρησιμοποίησε email.");break;
                    case "use_email": browserProof=challenge="";Render("Συνδέσου με τον κωδικό email σου.");break;
                    case "browser":
                        string id=(string)answer["challenge"];
                        if(!Regex.IsMatch(id,@"\A[a-f0-9]{48}\z")) throw new IOException();
                        Process.Start(new ProcessStartInfo("https://nillygraphics.com/nillyhub-google/?challenge="+id) { UseShellExecute=true });
                        challenge=id; browserProof=(string)answer["proof"]; Render("Ο κωδικός ισχύει για 3 λεπτά.");break;
                    case "sent":
                        challenge=(string)answer["challenge"];
                        Render("Ισχύει για 10 λεπτά. Για νέο κωδικό επίλεξε Αλλαγή email μετά από ένα λεπτό."); break;
                    case "signed_in":
                        if(action=="verify" || action=="google-exchange" || action=="complete-signup") { browserProof=registration="";string session=(string)answer["token"]; save(session,(string)answer["scope"]); token=session; }
                        email=(string)answer["email"];
                        object roleObj;
                        role=(answer.TryGetValue("role",out roleObj) && (roleObj as string)=="admin")?"admin":"";
                        challenge=""; signup=false;
                        if(action!="session"){ DialogResult=DialogResult.OK; return; }
                        Render("Η σύνδεση ισχύει αυτόματα σε όλη τη Nilly Suite για έως 14 ημέρες."); break;
                    case "expired":
                    case "signed_out":
                        save("",""); token=email=challenge=role=""; signup=accept.Checked=false;
                        ProbeGoogle();
                        Render(action=="logout-all"?"Έγινε αποσύνδεση από όλες τις συσκευές.":"Η σύνδεση έκλεισε."); break;
                    case "signup_needed":
                        string ticket=(string)answer["ticket"];
                        if(!Regex.IsMatch(ticket,@"\A[a-f0-9]{64}\z")) throw new IOException();
                        challenge=browserProof=""; signup=true; accept.Checked=false;
                        registration=ticket; Render("Η επιβεβαίωση ισχύει για 3 λεπτά."); break;
                    case "registration_expired":
                        registration=""; accept.Checked=false;
                        Render("Η επιβεβαίωση έληξε. Ζήτησε νέο κωδικό για εγγραφή."); break;
                    case "invalid_code":
                        Render("Ο κωδικός είναι λάθος ή έχει λήξει. Δοκίμασε ξανά."); break;
                    case "limited": status.Text="Έγιναν πολλές προσπάθειες. Δοκίμασε αργότερα."; break;
                    case "invalid": status.Text="Έλεγξε το email και τα στοιχεία που συμπλήρωσες."; break;
                    default: status.Text="Η υπηρεσία δεν είναι διαθέσιμη. Δοκίμασε αργότερα."; break;
                }
            }
            catch(Exception)
            {
                if(IsDisposed || Disposing) return;
                if(action=="logout" || action=="logout-all")
                {
                    try { save("",""); token=email=challenge=role=""; ProbeGoogle(); Render("Έγινε τοπική αποσύνδεση. Ο διακομιστής δεν απάντησε."); }
                    catch { status.Text="Δεν ήταν δυνατή η διαγραφή της τοπικής σύνδεσης."; }
                }
                else status.Text="Αποτυχία σύνδεσης ή αποθήκευσης. Δοκίμασε ξανά.";
            }
            finally
            {
                if(!IsDisposed && !Disposing)
                {
                    google.Enabled=loginTab.Enabled=signupTab.Enabled=submit.Enabled=change.Enabled=input.Enabled=accept.Enabled=logoutAll.Enabled=true;
                    if(registration!="") accept.Focus();
                    else if(token.Length==0) input.Focus();
                }
                pending=false;
            }
        }
    }

    internal sealed class AppCompareDialog : HubModalDialog
    {
        private static readonly Font FTitle = new Font("Segoe UI", 12.5f, FontStyle.Bold);
        private static readonly Font FSub = new Font("Segoe UI", 8.8f);
        private static readonly Font FHdr = new Font("Segoe UI", 8.6f, FontStyle.Bold);
        private static readonly Font FCell = new Font("Segoe UI", 8.8f);
        private static readonly Font FBold = new Font("Segoe UI", 8.8f, FontStyle.Bold);
        private static readonly Font FLink = new Font("Segoe UI", 7.8f, FontStyle.Underline);
        private readonly List<Panel> _rows = new List<Panel>();
        private Bitmap _iconBmp;

        public AppCompareDialog(SuiteApp app, string suiteRoot, bool dark, float scale, Action<SuiteApp> onPrimary, Action<SuiteApp> onSite)
            : base(app.DisplayName + " — Σύγκριση Πόρων (NillyHub)", dark, scale, 640,
                dark ? Color.FromArgb(20, 21, 25) : Color.FromArgb(245, 247, 251),
                dark ? Color.FromArgb(240, 244, 250) : Color.FromArgb(22, 24, 30),
                dark ? Color.FromArgb(48, 52, 62) : Color.FromArgb(214, 220, 230))
        {
            Color cardBg = dark ? Color.FromArgb(28, 30, 36) : Color.White;
            Color rowAlt = dark ? Color.FromArgb(24, 26, 32) : Color.FromArgb(248, 250, 253);
            Color muted = dark ? Color.FromArgb(146, 154, 170) : Color.FromArgb(95, 105, 120);
            Color border = dark ? Color.FromArgb(48, 52, 62) : Color.FromArgb(214, 220, 230);
            Color lime = dark ? Color.FromArgb(166, 226, 46) : Color.FromArgb(22, 128, 54);
            Color warn = dark ? Color.FromArgb(255, 148, 122) : Color.FromArgb(185, 48, 38);
            Color orange = Color.FromArgb(252, 150, 31);
            Color cyan = Color.FromArgb(102, 217, 239);

            // Load real crisp icon (local -> .iconcache -> vector fallback)
            string ico = (!string.IsNullOrEmpty(app.LocalDir) && !string.IsNullOrEmpty(app.IconFile)) ? Path.Combine(app.LocalDir, app.IconFile) : "";
            if (string.IsNullOrEmpty(ico) || !File.Exists(ico)) ico = GitHubClient.GetCachedIconPath(suiteRoot, app.RepoName);
            _iconBmp = (!string.IsNullOrEmpty(ico) && File.Exists(ico)) ? IconLoader.LoadCrispIcon(ico, Px(48)) : null;
            if (_iconBmp == null) _iconBmp = IconLoader.DrawPlaceholderIcon(app.Id, app.DisplayName, app.AccentColor, Px(48));

            Panel hdr = new Panel { BackColor = cardBg };
            PictureBox pic = new PictureBox { Left = Px(18), Top = Px(14), Width = Px(48), Height = Px(48), Image = _iconBmp, SizeMode = PictureBoxSizeMode.Zoom };
            string version = "";
            if (app.IsInstalled && app.HasUpdate && !string.IsNullOrEmpty(app.LocalVersion) && !string.IsNullOrEmpty(app.RemoteVersion))
                version = app.LocalVersion + " → " + app.RemoteVersion;
            else if (app.IsInstalled && !string.IsNullOrEmpty(app.LocalVersion))
                version = app.LocalVersion;
            else if (!string.IsNullOrEmpty(app.RemoteVersion))
                version = app.RemoteVersion;
            Label lblName = new Label { Font = FTitle, ForeColor = ForeColor, Text = app.DisplayName, UseMnemonic = false };
            Label lblMeta = new Label { Font = FSub, ForeColor = ForeColor, Text = version.Length == 0 ? app.ShortTag : version + "  ·  " + app.ShortTag, UseMnemonic = false };
            Label lblDesc = new Label { Font = FSub, ForeColor = muted, Text = app.Description, UseMnemonic = false };
            hdr.Controls.AddRange(new Control[] { pic, lblName, lblMeta, lblDesc });

            string replaces = !string.IsNullOrEmpty(app.Replaces) ? app.Replaces : "Βαριά εφαρμογή Windows / τρίτων";
            string dN = !string.IsNullOrEmpty(app.DiskNilly) ? app.DiskNilly : (app.IsInstalled && app.LocalExeBytes > 0 ? ("~" + Math.Max(1, app.LocalExeBytes / 1024) + " KB EXE") : "~50–90 KB Portable");
            string dW = !string.IsNullOrEmpty(app.DiskWin) ? app.DiskWin : "50 MB – 2 GB";
            string rN = !string.IsNullOrEmpty(app.RamNilly) ? app.RamNilly : "~12–25 MB (0 MB κλειστό)";
            string rW = !string.IsNullOrEmpty(app.RamWin) ? app.RamWin : "150–450 MB (+ background hosts)";
            string cN = !string.IsNullOrEmpty(app.CpuGpuNilly) ? app.CpuGpuNilly : "0% idle CPU · 0% idle GPU (Native Win32)";
            string cW = !string.IsNullOrEmpty(app.CpuGpuWin) ? app.CpuGpuWin : "WinUI / WebView2 / Electron + background services";

            Panel tbl = new Panel { BackColor = cardBg };
            tbl.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen bp = new Pen(border)) e.Graphics.DrawRectangle(bp, 0, 0, tbl.Width - 1, tbl.Height - 1);
            };

            AddRow(tbl, dark ? Color.FromArgb(34, 37, 45) : Color.FromArgb(234, 239, 246),
                "Μέτρηση", muted, app.DisplayName + " (Nilly Suite)", cyan, replaces, orange, FHdr, FHdr);
            AddRow(tbl, cardBg, "Χώρος στον Δίσκο", ForeColor, dN, lime, dW, warn, FBold, FCell);
            AddRow(tbl, rowAlt, "RAM (Ανοιχτό / Κλειστό)", ForeColor, rN, lime, rW, warn, FBold, FCell);
            AddRow(tbl, cardBg, "CPU & GPU Φόρτος", ForeColor, cN, lime, cW, warn, FBold, FCell);
            AddRow(tbl, rowAlt, "Παρασκήνιο (Services)", ForeColor, "0 services · 0 MB RAM όταν κλείσει", lime, "Updaters, Indexing & Telemetry 24/7", warn, FBold, FCell);
            AddRow(tbl, cardBg, "Άδεια & Ιδιωτικότητα", ForeColor, "0€ MIT · 100% τοπικό · Zero Admin", lime, "Συνδρομές / Διαφημίσεις / Cloud", warn, FBold, FCell);

            Color secondary = dark ? Color.FromArgb(36, 39, 46) : Color.FromArgb(236, 240, 246);
            Button btnAct = DialogButton(app.IsInstalled ? "▶ Άνοιγμα" : "Εγκατάσταση",
                FHdr, app.IsInstalled ? orange : cyan, Color.FromArgb(14, 18, 24), Color.Transparent);
            btnAct.AccessibleName = app.IsInstalled ? "Άνοιγμα " + app.DisplayName : "Εγκατάσταση " + app.DisplayName + " (0€)";
            btnAct.Click += delegate
            {
                Close();
                if (onPrimary != null) onPrimary(app);
            };

            Button btnWeb = DialogButton("↗ Σελίδα", FHdr, secondary, ForeColor, border);
            btnWeb.AccessibleName = "Σελίδα " + app.DisplayName + " στο nillygraphics.com";
            btnWeb.Click += delegate { if (onSite != null) onSite(app); };
            Button btnTerms = DialogButton("Όροι & Άδεια (0€ MIT)", FLink, BackColor, orange, Color.Transparent);
            btnTerms.Click += delegate { MainForm.OpenTerms(); };
            Button btnClose = DialogButton("Κλείσιμο", FHdr, secondary, ForeColor, border);
            btnClose.DialogResult = DialogResult.Cancel;

            Body.Controls.AddRange(new Control[] { hdr, tbl, btnTerms });
            SetContent(delegate(int width)
            {
                int pad = Px(16), left = pic.Right + Px(12);
                int textWidth = Math.Max(1, width - left - pad);
                int y = PlaceWrapped(lblName, left, Px(12), textWidth, Px(24));
                if (!string.IsNullOrEmpty(lblMeta.Text)) y = PlaceWrapped(lblMeta, left, y, textWidth, Px(16));
                y = PlaceWrapped(lblDesc, left, y + Px(3), textWidth, Px(16));
                hdr.SetBounds(0, 0, width, Math.Max(pic.Bottom, y) + Px(12));
                int tableWidth = Math.Max(1, width - pad * 2);
                int tableHeight = ArrangeRows(tableWidth);
                tbl.SetBounds(pad, hdr.Bottom + Px(12), tableWidth, tableHeight);
                int linkWidth = Math.Min(tableWidth, ButtonWidth(btnTerms));
                btnTerms.SetBounds(tbl.Right - linkWidth, tbl.Bottom + Px(4), linkWidth, ButtonHeight(btnTerms, linkWidth));
                return btnTerms.Bottom + Px(4);
            }, btnAct, btnWeb, btnClose);
            CancelButton = btnClose;
        }

        private void AddRow(Panel parent, Color bg, string c1, Color fg1, string c2, Color fg2, string c3, Color fg3, Font f1, Font fVal)
        {
            Panel row = new Panel { BackColor = bg };
            Label l1 = new Label { Font = f1, ForeColor = fg1, TextAlign = ContentAlignment.MiddleLeft, Text = c1, UseMnemonic = false };
            Label l2 = new Label { Font = fVal, ForeColor = fg2, TextAlign = ContentAlignment.MiddleLeft, Text = c2, UseMnemonic = false };
            Label l3 = new Label { Font = fVal, ForeColor = fg3, TextAlign = ContentAlignment.MiddleLeft, Text = c3, UseMnemonic = false };
            row.Controls.AddRange(new Control[] { l1, l2, l3 });
            parent.Controls.Add(row);
            _rows.Add(row);
        }

        private int ArrangeRows(int width)
        {
            int rowWidth = Math.Max(1, width - 2), pad = Px(10), gap = Px(12), top = 1;
            bool compact = rowWidth < Px(470);
            int labelWidth = compact ? 0 : rowWidth / 4;
            int left = pad + (compact ? 0 : labelWidth + gap);
            int available = Math.Max(2, rowWidth - pad - left - gap);
            int col = available / 2;
            for (int i = 0; i < _rows.Count; i++)
            {
                Panel row = _rows[i];
                Control metric = row.Controls[0], nilly = row.Controls[1], windows = row.Controls[2];
                metric.Visible = !compact || i > 0;
                int y = Px(6);
                if (compact && i > 0)
                    y = PlaceWrapped(metric, pad, y, Math.Max(1, rowWidth - pad * 2), Px(16)) + Px(2);
                int height = Math.Max(Px(22), Math.Max(WrappedHeight(nilly, col), WrappedHeight(windows, available - col)));
                if (!compact)
                {
                    height = Math.Max(height, WrappedHeight(metric, labelWidth));
                    metric.SetBounds(pad, y, labelWidth, height);
                }
                nilly.SetBounds(left, y, col, height);
                windows.SetBounds(left + col + gap, y, available - col, height);
                row.SetBounds(1, top, rowWidth, y + height + Px(6));
                top = row.Bottom;
            }
            return top + 1;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _iconBmp != null) { _iconBmp.Dispose(); _iconBmp = null; }
            base.Dispose(disposing);
        }
    }

    // ========================================================================
    // WINDOWS DEFAULT APPS AND CLIPBOARD SETTINGS
    // ========================================================================
    internal sealed class WindowsSwitchDialog : HubModalDialog
    {
        private static readonly Font DlgFont = new Font("Segoe UI", 9f);
        private static readonly Font DlgBold = new Font("Segoe UI", 9f, FontStyle.Bold);

        public WindowsSwitchDialog(bool dark, string suiteRoot, float scale)
            : base("NillyHub — Ρυθμίσεις Windows & Ασφαλής Αφαίρεση Bloat", dark, scale, 510,
                dark ? Color.FromArgb(24, 25, 30) : Color.White, dark ? Color.White : Color.Black,
                dark ? Color.FromArgb(62, 68, 80) : Color.FromArgb(204, 210, 220))
        {
            Color secondary = dark ? Color.FromArgb(38, 42, 50) : Color.FromArgb(240, 243, 248);
            Color buttonFg = dark ? Color.FromArgb(240, 244, 250) : Color.FromArgb(22, 24, 30);
            Color border = dark ? Color.FromArgb(62, 68, 80) : Color.FromArgb(204, 210, 220);
            Label guide = new Label
            {
                Font = DlgFont, UseMnemonic = false,
                Text = "1) Όρισε τα εργαλεία της Nilly Suite ως προεπιλογές Windows.\r\n2) Προαιρετικά άνοιξε το NillyUninstall Pro για 100% ασφαλή αφαίρεση βαριών Windows 11 Bloat Apps (1-κλικ επαναφορά από Microsoft Store)."
            };
            Button defaults = DialogButton("Προεπιλογές Windows", DlgFont, secondary, buttonFg, border);
            Button clipboard = DialogButton("Πρόχειρο & Συγχρονισμός", DlgFont, secondary, buttonFg, border);
            defaults.Click += delegate { OpenSettings("ms-settings:defaultapps"); };
            clipboard.Click += delegate { OpenSettings("ms-settings:clipboard"); };
            Button bloat = DialogButton("✕ Ασφαλής Αφαίρεση Windows 11 Bloat (NillyUninstall Pro)", DlgBold,
                Color.FromArgb(252, 150, 31), Color.FromArgb(14, 18, 24), Color.Transparent);
            bloat.Click += delegate
            {
                string exe = Path.Combine(suiteRoot ?? "", @"NillyUninstallPro\NillyUninstallPro.exe");
                if (!File.Exists(exe))
                {
                    string alt = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\NillyUninstallPro\NillyUninstallPro.exe");
                    if (File.Exists(alt)) exe = Path.GetFullPath(alt);
                }
                if (File.Exists(exe))
                {
                    try { Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe), UseShellExecute = true }); Close(); }
                    catch (Exception ex) { MessageBox.Show(ex.Message, "NillyHub"); }
                }
                else
                {
                    MessageBox.Show(this, "Εγκατάστησε πρώτα το «NillyUninstall Pro» από το NillyHub με 1 κλικ!", "NillyHub", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            };
            Button close = DialogButton("Κλείσιμο", DlgFont, secondary, buttonFg, border);
            close.DialogResult = DialogResult.Cancel;
            Body.Controls.AddRange(new Control[] { guide, defaults, clipboard, bloat });
            SetContent(delegate(int width)
            {
                int pad = Px(16), gap = Px(8), available = Math.Max(1, width - pad * 2);
                int y = PlaceWrapped(guide, pad, pad, available, Px(32)) + Px(12);
                if (available >= Px(360))
                {
                    int slot = (available - gap) / 2;
                    int height = Math.Max(ButtonHeight(defaults, slot), ButtonHeight(clipboard, available - slot - gap));
                    defaults.SetBounds(pad, y, slot, height);
                    clipboard.SetBounds(pad + slot + gap, y, available - slot - gap, height);
                }
                else
                {
                    defaults.SetBounds(pad, y, available, ButtonHeight(defaults, available));
                    clipboard.SetBounds(pad, defaults.Bottom + gap, available, ButtonHeight(clipboard, available));
                }
                bloat.SetBounds(pad, clipboard.Bottom + gap, available, ButtonHeight(bloat, available));
                return bloat.Bottom + Px(12);
            }, close);
            CancelButton = close;
        }

        private void OpenSettings(string page)
        {
            try { Process.Start(new ProcessStartInfo(page) { UseShellExecute = true }); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "NillyHub"); }
        }
    }

    internal sealed class SuiteInstallDialog : HubModalDialog
    {
        private static readonly Font FTitle = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        private static readonly Font FTrust = new Font("Segoe UI", 8.3f, FontStyle.Bold);
        private static readonly Font FInfo = new Font("Segoe UI", 8.6f);
        private static readonly Font FAction = new Font("Segoe UI", 9f);
        private static readonly Font FBold = new Font("Segoe UI", 9f, FontStyle.Bold);
        private readonly CheckBox _install, _windows;

        public bool InstallSuite { get { return _install.Checked; } }
        public bool OpenWindowsSettings { get { return _windows.Checked; } }

        public SuiteInstallDialog(bool dark, float scale, string suiteSize, int pending)
            : base("Όλη η NillyGraphics Suite & Ασφαλής Αντικατάσταση Windows", dark, scale, 510,
                dark ? Color.FromArgb(22, 24, 29) : Color.FromArgb(245, 247, 250),
                dark ? Color.FromArgb(242, 244, 248) : Color.FromArgb(22, 24, 30),
                dark ? Color.FromArgb(54, 58, 68) : Color.FromArgb(212, 218, 228))
        {
            Color card = dark ? Color.FromArgb(30, 33, 40) : Color.White;
            Color muted = dark ? Color.FromArgb(156, 164, 178) : Color.FromArgb(88, 98, 114);
            Color green = dark ? Color.FromArgb(166, 226, 46) : Color.FromArgb(24, 128, 36);
            Color orange = Color.FromArgb(252, 150, 31);
            Color border = dark ? Color.FromArgb(54, 58, 68) : Color.FromArgb(212, 218, 228);

            Label title = new Label
            {
                UseMnemonic = false, Font = FTitle,
                Text = "⇄  Όλη η NillyGraphics Suite αντί για τα βαριά Windows Defaults"
            };
            Label trust = new Label
            {
                UseMnemonic = false, Font = FTrust, ForeColor = green,
                BackColor = dark ? Color.FromArgb(24, 44, 28) : Color.FromArgb(232, 248, 236),
                Padding = new Padding(Px(8), Px(4), Px(8), Px(4)), TextAlign = ContentAlignment.MiddleCenter,
                Text = "✓ 100% Ασφαλές  ·  Zero Admin  ·  SHA-256 Επαλήθευση  ·  100% Αναστρέψιμο"
            };
            Label info = new Label
            {
                UseMnemonic = false, BackColor = card, ForeColor = muted, Font = FInfo,
                Padding = new Padding(Px(10), Px(8), Px(10), Px(8)),
                Text = "• Εγκαθιστά όλη τη σουίτα (~" + suiteSize + " σύνολο αντί ~6 GB, 0€ MIT, 0 MB background RAM).\r\n" +
                       "• Αντικαθιστά με ασφάλεια τα βαριά Windows Defaults (Photos, Paint, Notepad, Calculator, " +
                       "Media Player, Snipping Tool, Explorer, Task Manager, Search, Clipboard & Uninstaller).\r\n" +
                       "• Κρατάει όλους τους codecs & τα προσωπικά σου αρχεία — επαναφορά όποτε θες από Microsoft Store."
            };
            _install = new CheckBox
            {
                Font = FBold, UseMnemonic = false, Checked = pending > 0, Enabled = pending > 0,
                Text = pending > 0 ? "Λήψη / Ενημέρωση " + pending + " εργαλείων της Nilly Suite (SHA-256)" :
                    "✓ Όλα τα εργαλεία της Nilly Suite είναι ήδη εγκατεστημένα & ενημερωμένα"
            };
            _windows = new CheckBox
            {
                Font = FBold, UseMnemonic = false, ForeColor = green, Checked = true,
                Text = "Ασφαλής Αντικατάσταση Windows Defaults (άνοιγμα οδηγού επιβεβαίωσης)"
            };
            Button cancel = DialogButton("Άκυρο", FAction, card, ForeColor, border);
            cancel.DialogResult = DialogResult.Cancel;
            Button go = DialogButton(pending > 0 ? "⇄ Εγκατάσταση & Defaults" : "⇄ Αντικατάσταση Windows",
                FBold, orange, Color.FromArgb(14, 18, 24), Color.Transparent);
            go.Click += delegate
            {
                if (!_install.Checked && !_windows.Checked)
                {
                    MessageBox.Show(this, "Επίλεξε τουλάχιστον μία ενέργεια.", "NillyHub", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                DialogResult = DialogResult.OK;
            };
            Body.Controls.AddRange(new Control[] { title, trust, info, _install, _windows });
            SetContent(delegate(int width)
            {
                int pad = Px(16), gap = Px(8), available = Math.Max(1, width - pad * 2);
                int y = PlaceWrapped(title, pad, pad, available, Px(24)) + gap;
                y = PlaceWrapped(trust, pad, y, available, Px(26)) + gap;
                y = PlaceWrapped(info, pad, y, available, Px(40)) + gap;
                foreach (CheckBox option in new[] { _install, _windows })
                {
                    int height = Math.Max(Px(26), WrappedHeight(option, available - Px(24)) + Px(4));
                    option.SetBounds(pad, y, available, height);
                    y += height + Px(4);
                }
                return y + gap;
            }, cancel, go);
            AcceptButton = go;
            CancelButton = cancel;
        }
    }

    // ========================================================================
    // MAIN HUB WINDOW
    // ========================================================================
    internal sealed class MainForm : Form
    {
        private static readonly Font FontBrand = new Font("Segoe UI", 11.5f, FontStyle.Bold);
        private static readonly Font FontSub = new Font("Segoe UI", 8.6f);
        private static readonly Font FontPill = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        private static readonly Font FontInput = new Font("Segoe UI", 9f);
        private static readonly Font FontFooter = new Font("Segoe UI", 8.2f);
        private static readonly Font FontBanner = new Font("Segoe UI", 8.5f, FontStyle.Bold);

        private readonly string _suiteRoot;
        private readonly List<SuiteApp> _apps;
        private readonly List<SquareAppTile> _tiles = new List<SquareAppTile>();
        private readonly ToolTip _sharedTip = new ToolTip();
        private readonly float _uiScale;
        private bool _dark = true;
        private string _filterMode = "all";
        private bool _checking = false;
        private Bitmap _hubLogoBmp;

        private Panel _leftBrand;
        private Panel _header;
        private Label _lblTitle, _lblCount;
        private TextBox _txtSearch;
        private AkButton _btnFAll, _btnFInst, _btnFUpd, _btnCheck, _btnSuiteAll, _btnWinSwap, _btnTheme, _btnMore;
        private AkButton[] _filters, _actions, _compactActions;
        private ContextMenuStrip _moreMenu, _accountMenu;
        private bool _arrangingHeader, _arrangingGrid;

        private DoubleBufferedFlowPanel _grid;
        private Label _emptyGrid;
        private Panel _footer;
        private Label _lblStatus, _lblCredit, _lblTerms;
        private const string CreditText = "nillygraphics.com";
        private AkButton _btnHubUpd, _account;
        private string _hubUpdTag;
        private System.Windows.Forms.Timer _syncTimer, _sessionTimer;
        private bool _hubUpdating = false;
        private bool _signed = false;
        private long _lastSessionStamp = -1;
        private IntPtr _hIconBig = IntPtr.Zero, _hIconSmall = IntPtr.Zero;
        private string _suiteSizeLabel = "1,65 MB";

        public MainForm(bool smokeMode) : this(smokeMode, 0) { }

        internal MainForm(bool smokeMode, int dpiOverride)
        {
            if (dpiOverride > 0) _uiScale = dpiOverride / 96f;
            else
            {
                using (Graphics display = Graphics.FromHwnd(IntPtr.Zero)) _uiScale = display.DpiX / 96f;
            }
            AutoScaleMode = AutoScaleMode.None; // Geometry is scaled below; WinForms point fonts already follow system DPI.
            _suiteRoot = SuiteCatalog.DetectSuiteRoot();
            _apps = SuiteCatalog.BuildDefaultCatalog();
            for (int i = 0; i < _apps.Count; i++) SuiteCatalog.RefreshLocalState(_apps[i], _suiteRoot);

            Text = "NillyHub — Nilly graphics";
            int maxH = Px(760), initW = Px(1160);
            int minW = Px(460), minH = Px(350);
            try
            {
                Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                minW = Math.Min(minW, wa.Width);
                minH = Math.Min(minH, wa.Height);
                maxH = Math.Min(maxH, Math.Max(minH, wa.Height - Px(24)));
                initW = Math.Min(initW, Math.Max(minW, wa.Width - Px(32)));
            }
            catch { }
            Size = new Size(initW, maxH);
            MinimumSize = new Size(minW, minH);
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;

            string icoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "NillyHub.ico");
            try
            {
                if (File.Exists(icoPath)) Icon = new Icon(icoPath);
                else Icon = IconLoader.LoadEmbeddedWindowIcon("NillyHub.ico") ?? Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch { }
            HandleCreated += delegate
            {
                Native.ApplyWindowTaskbarIdentity(Handle, "NillyGraphics.NillyHub", "NillyHub", Application.ExecutablePath, ref _hIconBig, ref _hIconSmall);
            };
            _hubLogoBmp = IconLoader.LoadCrispIcon(icoPath, Px(32))
                ?? IconLoader.LoadEmbeddedResourceIcon("NillyHub.ico", Px(32))
                ?? IconLoader.DrawPlaceholderIcon("hub", "NillyHub", Color.FromArgb(252, 150, 31), Px(32));

            BuildUi();
            LoadInstantCache();
            EnsureTilesForAllApps();
            ApplyFilters();
            _dark = ReadSuiteDark(true);
            SyncAccountState(false);
            Activated += delegate { SyncAccountState(true); };
            Resize += delegate { if (WindowState == FormWindowState.Minimized) Native.TrimWorkingSet(); };
            ApplyTheme();

            if (!smokeMode)
            {
                _syncTimer = new System.Windows.Forms.Timer { Interval = 15 * 60 * 1000 };
                _syncTimer.Tick += delegate { if (WindowState != FormWindowState.Minimized) CheckGitHubUpdatesAsync(false); };
                _sessionTimer = new System.Windows.Forms.Timer { Interval = 3000 };
                _sessionTimer.Tick += delegate { if (WindowState != FormWindowState.Minimized) PollSharedSession(); };
                FormClosed += delegate
                {
                    _syncTimer.Dispose();
                    _sessionTimer.Dispose();
                };
                Shown += delegate
                {
                    Native.SetCueBanner(_txtSearch, "Αναζήτηση… (Ctrl+F)");
                    EnsureStandaloneShortcuts(false);
                    CheckGitHubUpdatesAsync(false);
                    _syncTimer.Start();
                    _sessionTimer.Start();
                    Native.TrimWorkingSet();
                };
            }
        }

        private int Px(int logical) { return (int)Math.Round(logical * _uiScale); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.F)
            {
                _txtSearch.Focus();
                _txtSearch.SelectAll();
                e.Handled = true;
                e.SuppressKeyPress = true;
                return;
            }
            if (e.KeyCode == Keys.Escape && (!string.IsNullOrEmpty(_txtSearch.Text) || _filterMode != "all"))
            {
                _txtSearch.Text = "";
                _filterMode = "all";
                StylePills();
                ApplyFilters(false);
                e.Handled = true;
                e.SuppressKeyPress = true;
                return;
            }
            base.OnKeyDown(e);
        }

        private void BuildUi()
        {
            // Top Comparison Banner (docked at the very top: y = 0..28)

            // Header groups reflow based on their measured width, with a native menu at compact widths.
            _header = new Panel { Dock = DockStyle.Top, Height = Px(56) };

            _leftBrand = new Panel { Size = new Size(Px(190), Px(36)), AccessibleName = "NillyHub" };
            PictureBox picLogo = new PictureBox { Left = 0, Top = Px(1), Width = Px(32), Height = Px(32), Image = _hubLogoBmp, SizeMode = PictureBoxSizeMode.Zoom };
            _lblTitle = new Label { Left = Px(40), Width = Px(148), Height = Px(21), Font = FontBrand, Text = "NillyHub", UseMnemonic = false, AutoEllipsis = true };
            _lblCount = new Label { Left = Px(40), Top = Px(21), Width = Px(148), Height = Px(15), Font = FontSub, Text = "Nilly graphics Suite", UseMnemonic = false, AutoEllipsis = true };
            _leftBrand.Controls.AddRange(new Control[] { picLogo, _lblTitle, _lblCount });

            _btnTheme = MkPill("", 34, AkKind.Secondary, AkIcon.Sun, delegate { ToggleSuiteTheme(); });
            _btnTheme.AccessibleName = "Αλλαγή εμφάνισης (σκούρα ή φωτεινή)";
            _account = MkPill("", 50, AkKind.Avatar, AkIcon.Person, delegate { ShowAccountMenu(); });
            _account.Name = "hubAccount";
            _account.AccessibleName = "Λογαριασμός Nilly Graphics";
            _account.Hint = "Κοινός λογαριασμός σε όλη τη Nilly Suite";
            _account.PreviewKeyDown += delegate(object sender, PreviewKeyDownEventArgs e)
            { if (e.KeyCode == Keys.Down) e.IsInputKey = true; };
            _account.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode != Keys.Down) return;
                e.SuppressKeyPress = true;
                ShowAccountMenu();
            };
            _btnWinSwap = MkPill("Windows", 98, AkKind.Secondary, AkIcon.Swap, delegate { OpenWindowsSwitchWizard(); });
            _btnSuiteAll = MkPill("Διαχείριση σουίτας", 178, AkKind.AccentOutline, AkIcon.Download, delegate { InstallOrUpdateFullSuite(); });
            _btnCheck = MkPill("Συγχρονισμός", 74, AkKind.Secondary, AkIcon.Refresh, delegate { CheckGitHubUpdatesAsync(true); });
            _btnMore = MkPill("⋯", 38, AkKind.Secondary, AkIcon.None, delegate { ShowMoreMenu(); });
            _btnMore.AccessibleName = "Περισσότερες ενέργειες";
            _btnMore.PreviewKeyDown += delegate(object sender, PreviewKeyDownEventArgs e)
            { if (e.KeyCode == Keys.Down) e.IsInputKey = true; };
            _btnMore.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode != Keys.Down) return;
                e.SuppressKeyPress = true;
                ShowMoreMenu();
            };

            _txtSearch = new TextBox { Width = Px(140), BorderStyle = BorderStyle.None, Font = FontInput, AccessibleName = "Αναζήτηση εφαρμογών" };
            _txtSearch.TextChanged += delegate { ApplyFilters(false); };
            _txtSearch.GotFocus += delegate { _header.Invalidate(); };
            _txtSearch.LostFocus += delegate { _header.Invalidate(); };

            _btnFUpd = MkPill("Ενημερώσεις", 84, AkKind.Tab, AkIcon.None, delegate { _filterMode = "updates"; ApplyFilters(false); StylePills(); });
            _btnFInst = MkPill("Τοπικά", 90, AkKind.Tab, AkIcon.None, delegate { _filterMode = "installed"; ApplyFilters(false); StylePills(); });
            _btnFAll = MkPill("Όλα", 78, AkKind.Tab, AkIcon.None, delegate { _filterMode = "all"; ApplyFilters(false); StylePills(); });
            _filters = new[] { _btnFAll, _btnFInst, _btnFUpd };
            _actions = new[] { _btnCheck, _btnSuiteAll, _btnWinSwap, _btnTheme, _account };
            _compactActions = new[] { _btnCheck, _btnMore, _btnTheme, _account };
            for (int i = 0; i < _filters.Length; i++)
            {
                int current = i;
                _filters[i].PreviewKeyDown += delegate(object sender, PreviewKeyDownEventArgs e)
                {
                    if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Right || e.KeyCode == Keys.Home || e.KeyCode == Keys.End)
                        e.IsInputKey = true;
                };
                _filters[i].KeyDown += delegate(object sender, KeyEventArgs e)
                {
                    int next = e.KeyCode == Keys.Left ? (current + 2) % 3 :
                        e.KeyCode == Keys.Right ? (current + 1) % 3 :
                        e.KeyCode == Keys.Home ? 0 : e.KeyCode == Keys.End ? 2 : -1;
                    if (next < 0) return;
                    _filters[next].Focus();
                    _filters[next].PerformClick();
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                };
            }

            _btnCheck.Hint = "Συγχρονισμός GitHub";
            _btnSuiteAll.Hint = "Εγκατάσταση ή ενημέρωση της NillyGraphics Suite και ρυθμίσεις προεπιλογών Windows";
            _btnWinSwap.Hint = "Επιλογή προεπιλογών Windows";
            _btnTheme.Hint = "Εναλλαγή σκοτεινού / φωτεινού θέματος";
            _btnTheme.AccessibleName = _btnTheme.Hint;
            _btnMore.Hint = _btnMore.AccessibleName;
            _sharedTip.SetToolTip(_txtSearch, "Αναζήτηση (Ctrl+F)");

            _header.Controls.AddRange(new Control[] { _leftBrand, _btnFAll, _btnFInst, _btnFUpd, _txtSearch, _btnCheck, _btnSuiteAll, _btnWinSwap, _btnMore, _btnTheme, _account });
            _header.Paint += delegate(object s, PaintEventArgs pe)
            {
                using (Pen p = new Pen(_dark ? Color.FromArgb(59, 64, 78) : Color.FromArgb(222, 226, 232)))
                    pe.Graphics.DrawLine(p, 0, _header.Height - 1, _header.Width, _header.Height - 1);
                var g=pe.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
                int x=_txtSearch.Left-Px(34),y=_txtSearch.Top+_txtSearch.Height/2;
                using(var curve=AkDraw.RoundRect(x+.5f,y-Px(17)+.5f,_txtSearch.Width+Px(46)-1,Px(34)-1,Px(10)))
                using(var b=new SolidBrush(_txtSearch.BackColor))
                using(var edge=new Pen(_txtSearch.Focused?Color.FromArgb(252,150,31):(_dark?Color.FromArgb(68,74,91):Color.FromArgb(191,203,219)))){
                    g.FillPath(b,curve);g.DrawPath(edge,curve);
                }
                AkDraw.DrawIcon(g,AkIcon.Search,x+Px(17),y,Px(15),_lblCount.ForeColor);
            };
            _header.ClientSizeChanged += delegate { LayoutResponsiveHeader(); _header.Invalidate(); };
            foreach (AkButton button in new[] { _btnFAll, _btnFInst, _btnFUpd, _btnSuiteAll })
                button.TextChanged += delegate { LayoutResponsiveHeader(); };

            // Minimal Footer (docked at bottom)
            _footer = new Panel { Dock = DockStyle.Bottom, Height = Px(48) };
            _footer.Paint += delegate(object s, PaintEventArgs pe)
            {
                using (Pen p = new Pen(_dark ? Color.FromArgb(59, 64, 78) : Color.FromArgb(222, 226, 232)))
                    pe.Graphics.DrawLine(p, 0, 0, _footer.Width, 0);
            };
            _lblStatus = new Label { TextAlign = ContentAlignment.MiddleLeft, Font = FontFooter, UseMnemonic = false, AutoEllipsis = true, Text = "Έτοιμο" };
            _btnHubUpd = new AkButton
            {
                Visible = false, Kind = AkKind.Primary, Icon = AkIcon.Download, Radius = Px(6), VisualScale = _uiScale,
                Font = FontPill, Text = "Hub Update"
            };
            _btnHubUpd.Click += delegate { RunHubSelfUpdate(); };
            _btnHubUpd.Hint = "Αυτόματη SHA-256 ενημέρωση του NillyHub από GitHub";
            _lblCredit = new Label { TextAlign = ContentAlignment.MiddleRight, Font = FontFooter, Cursor = Cursors.Hand, UseMnemonic = false, Text = CreditText };
            _lblCredit.Click += delegate { try { Process.Start(new ProcessStartInfo("https://nillygraphics.com/") { UseShellExecute = true }); } catch { } };
            _lblTerms = new Label { Name = "lblTerms", TextAlign = ContentAlignment.MiddleRight, Font = FontFooter, Cursor = Cursors.Hand, UseMnemonic = false, ForeColor = Color.FromArgb(142, 150, 165), Text = "Όροι & Άδεια (MIT)" };
            _lblTerms.Click += delegate { OpenTerms(); };
            _sharedTip.SetToolTip(_lblTerms, "Όροι Χρήσης, Άδεια MIT (0€) & Πολιτική Απορρήτου — nillygraphics.com");
            _footer.Controls.Add(_lblStatus);
            _footer.Controls.Add(_btnHubUpd);
            _footer.Controls.Add(_lblTerms);
            _footer.Controls.Add(_lblCredit);
            _footer.ClientSizeChanged += delegate { LayoutResponsiveFooter(); };
            _btnHubUpd.VisibleChanged += delegate { LayoutResponsiveFooter(); };
            _btnHubUpd.TextChanged += delegate { LayoutResponsiveFooter(); };

            // Flicker-free Double-Buffered Square Grid (docked Fill — MUST be z-index 0 so NOTHING clips Row 1!)
            _grid = new DoubleBufferedFlowPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                WrapContents = true,
                Padding = new Padding(Px(14))
            };
            _grid.HandleCreated += delegate { Native.SetDarkScrollbars(_grid, _dark); };
            _grid.ClientSizeChanged += delegate { LayoutGridPadding(); };
            _header.TabIndex = 0;
            _grid.TabIndex = 1;
            _footer.TabIndex = 2;

            // CRITICAL WinForms Docking Order: back-to-front!
            Controls.Add(_grid);
            Controls.Add(_footer);
            Controls.Add(_header);
            LayoutResponsiveHeader();
            LayoutResponsiveFooter();
            LayoutGridPadding();
        }

        private void LayoutResponsiveHeader()
        {
            if (_arrangingHeader || _actions == null || _header.ClientSize.Width <= 0) return;
            _arrangingHeader = true;
            _header.SuspendLayout();
            try
            {
                int pad = Px(20), gap = Px(8), groupGap = Px(16), top = Px(14);
                int content = Math.Max(1, _header.ClientSize.Width - pad * 2);
                int right = pad + content;
                _btnCheck.Width = PillWidth(_btnCheck, 74);
                _btnSuiteAll.Width = PillWidth(_btnSuiteAll, 178);
                _btnWinSwap.Width = PillWidth(_btnWinSwap, 98);
                _btnFAll.Width = PillWidth(_btnFAll, 78);
                _btnFInst.Width = PillWidth(_btnFInst, 90);
                _btnFUpd.Width = PillWidth(_btnFUpd, 84);

                int brandWidth = Math.Max(Px(152), TextWidth(_lblCount.Text, _lblCount.Font) + Px(48));
                int filtersWidth = GroupWidth(_filters, gap);
                if (filtersWidth > content && content > gap * 2)
                {
                    int slot = (content - gap * 2) / 3;
                    foreach (AkButton item in _filters) item.Width = slot;
                    filtersWidth = GroupWidth(_filters, gap);
                }
                int actionsWidth = GroupWidth(_actions, gap);
                int minSearch = Px(134);
                int wideGroupGap = Px(12);
                bool wide = brandWidth + filtersWidth + actionsWidth + minSearch + wideGroupGap * 2 + gap <= content;
                if (wide) groupGap = wideGroupGap;
                bool compact = brandWidth + groupGap + actionsWidth > content;
                AkButton[] actions = compact ? _compactActions : _actions;
                if (!compact && _moreMenu != null) _moreMenu.Close();
                if (compact && (_btnSuiteAll.Focused || _btnWinSwap.Focused))
                {
                    _btnMore.Visible = true;
                    _btnMore.Focus();
                }
                else if (!compact && _btnMore.Focused)
                {
                    _btnSuiteAll.Visible = true;
                    _btnSuiteAll.Focus();
                }
                _btnSuiteAll.Visible = !compact;
                _btnWinSwap.Visible = !compact;
                _btnMore.Visible = compact;
                actionsWidth = GroupWidth(actions, gap);
                int actionsLeft = right - actionsWidth;
                brandWidth = Math.Max(1, Math.Min(brandWidth, actionsLeft - pad - groupGap));
                _leftBrand.SetBounds(pad, top, brandWidth, Px(36));
                _lblTitle.Width = _lblCount.Width = Math.Max(1, brandWidth - _lblTitle.Left);

                int row = Math.Max(Px(36), _txtSearch.PreferredHeight + Px(8));
                int firstHeight = Math.Max(row, _leftBrand.Height);
                int topButtons = top + (firstHeight - row) / 2;
                int tab = 0;
                if (!wide) PlaceButtons(actions, actionsLeft, topButtons, row, gap, ref tab);

                int filterLeft = wide ? _leftBrand.Right + groupGap : pad;
                int filterTop = wide ? topButtons : top + firstHeight + gap;
                int searchLeft = PlaceButtons(_filters, filterLeft, filterTop, row, gap, ref tab);
                int searchRight = wide ? actionsLeft - groupGap : right;
                int searchTop = filterTop;
                if (!wide && searchRight - searchLeft < minSearch)
                {
                    searchTop += row + gap;
                    searchLeft = pad;
                }
                int searchW = Math.Max(1, searchRight - searchLeft);
                if (wide) searchW = Math.Min(Px(244), searchW);
                _txtSearch.SetBounds(searchLeft+Px(34), searchTop + (row - _txtSearch.PreferredHeight) / 2, Math.Max(1,searchW-Px(46)), _txtSearch.PreferredHeight);
                _header.Invalidate();
                _txtSearch.TabIndex = tab++;
                if (wide) PlaceButtons(actions, actionsLeft, topButtons, row, gap, ref tab);
                _header.Height = (wide ? top + firstHeight : searchTop + row) + top;
            }
            finally
            {
                _arrangingHeader = false;
                _header.ResumeLayout(false);
            }
        }

        private static int TextWidth(string text, Font font)
        {
            return TextRenderer.MeasureText(text, font, new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
        }

        private int PillWidth(AkButton button, int minimum)
        {
            return Math.Max(Px(minimum), TextWidth(button.Text, button.Font) + Px(button.Icon == AkIcon.None ? 16 : 38));
        }

        private static int GroupWidth(AkButton[] buttons, int gap)
        {
            int width = gap * (buttons.Length - 1);
            foreach (AkButton button in buttons) width += button.Width;
            return width;
        }

        private static int PlaceButtons(AkButton[] buttons, int left, int top, int height, int gap, ref int tab)
        {
            foreach (AkButton button in buttons)
            {
                button.SetBounds(left, top, button.Width, height);
                button.TabIndex = tab++;
                left += button.Width + gap;
            }
            return left;
        }

        private void LayoutResponsiveFooter()
        {
            if (_lblTerms == null || _footer.ClientSize.Width <= 0) return;
            int pad = Px(14), gap = Px(10), y = Px(6), h = _footer.ClientSize.Height - y * 2;
            if (h <= 0) return;
            int right = _footer.ClientSize.Width - pad;
            int minStatus = Math.Min(Px(148), Math.Max(1, (right - pad) / 2));
            if (_btnHubUpd.Visible)
            {
                int width = Math.Max(1, Math.Min(PillWidth(_btnHubUpd, 148), right - pad - minStatus - gap));
                right -= width;
                _btnHubUpd.SetBounds(right, y, width, h);
                right -= gap;
            }
            int termsW = TextWidth(_lblTerms.Text, _lblTerms.Font) + Px(8);
            int creditW = TextWidth(CreditText, _lblCredit.Font) + Px(8);
            string credit = CreditText;
            if (creditW + termsW + gap * 2 > right - pad - minStatus)
            {
                credit = "nillygraphics.com";
                creditW = TextWidth(credit, _lblCredit.Font) + Px(8);
            }
            bool showTerms = right - pad - minStatus >= termsW + gap;
            bool showCredit = right - pad - minStatus >= creditW + gap + (showTerms ? termsW + gap : 0);
            _lblTerms.Visible = showTerms;
            _lblCredit.Visible = showCredit;
            if (showCredit)
            {
                _lblCredit.Text = credit;
                right -= creditW;
                _lblCredit.SetBounds(right, y, creditW, h);
                right -= gap;
            }
            if (showTerms)
            {
                right -= termsW;
                _lblTerms.SetBounds(right, y, termsW, h);
                right -= gap;
            }
            _lblStatus.SetBounds(pad, y, Math.Max(1, right - pad), h);
        }

        internal static void OpenTerms()
        {
            try { Process.Start(new ProcessStartInfo("https://nillygraphics.com/terms-and-conditions/el/#free-software") { UseShellExecute = true }); }
            catch { }
        }

        private void ShowMoreMenu()
        {
            if (!_btnMore.Visible || _moreMenu != null) return;
            ContextMenuStrip menu = HubMenuColors.CreateMenu(_dark, FontPill);
            _moreMenu = menu;
            ToolStripMenuItem suite = new ToolStripMenuItem(_btnSuiteAll.Text) { Enabled = _btnSuiteAll.Enabled };
            suite.Click += delegate { InstallOrUpdateFullSuite(); };
            ToolStripMenuItem settings = new ToolStripMenuItem("Προεπιλογές Windows");
            settings.Click += delegate { OpenWindowsSwitchWizard(); };
            ToolStripMenuItem shortcutItem = new ToolStripMenuItem("Δημιουργία συντόμευσης NillyHub");
            shortcutItem.Click += delegate
            {
                EnsureStandaloneShortcuts(true);
                _lblStatus.Text = "✓ Δημιουργήθηκε συντόμευση NillyHub (Επιφάνεια Εργασίας & Start Menu).";
            };
            menu.Items.Add(suite);
            menu.Items.Add(settings);
            menu.Items.Add(shortcutItem);
            if (!_lblTerms.Visible)
            {
                menu.Items.Add(new ToolStripSeparator());
                ToolStripMenuItem terms = new ToolStripMenuItem(_lblTerms.Text);
                terms.Click += delegate { OpenTerms(); };
                menu.Items.Add(terms);
            }
            menu.Closed += delegate
            {
                _moreMenu = null;
                HubMenuColors.ReleaseAfterClose(menu, this, delegate
                {
                    if (!IsDisposed && !Disposing && _moreMenu == null && _btnMore.Visible) _btnMore.Focus();
                });
            };
            menu.Show(_btnMore, new Point(_btnMore.Width, _btnMore.Height + Px(4)), ToolStripDropDownDirection.BelowLeft);
        }

        private void LayoutGridPadding()
        {
            if (_grid == null || _arrangingGrid || _grid.ClientSize.Width <= 0) return;
            _arrangingGrid = true;
            try
            {
                // Reserve the same gutter on an empty/filtered list, so columns do not jump.
                int gutter = _grid.VerticalScroll.Visible ? 0 : SystemInformation.VerticalScrollBarWidth;
                int usable = Math.Max(1, _grid.ClientSize.Width - gutter);
                int tileStep = _tiles.Count == 0 ? Px(196) + Px(8) * 2 : _tiles[0].Width + _tiles[0].Margin.Horizontal;
                int edge = Px(14);
                int columns = Math.Max(1, (usable - edge * 2) / tileStep);
                int left = Math.Max(0, (usable - columns * tileStep) / 2);
                Padding next = new Padding(left, edge, Math.Min(left, edge) + gutter, Px(16));
                if (_grid.Padding != next) _grid.Padding = next;
                if (_emptyGrid != null && _emptyGrid.Visible)
                    _emptyGrid.Width = Math.Max(1, Math.Min(Px(380), _grid.ClientSize.Width - next.Horizontal));
            }
            finally { _arrangingGrid = false; }
        }

        private void EnsureTilesForAllApps()
        {
            HashSet<SuiteApp> have = new HashSet<SuiteApp>();
            for (int i = 0; i < _tiles.Count; i++) have.Add(_tiles[i].App);
            bool anyNew = false;
            _grid.SuspendLayout();
            for (int i = 0; i < _apps.Count; i++)
            {
                if (have.Contains(_apps[i])) continue;
                SquareAppTile tile = new SquareAppTile(_apps[i], _sharedTip, _uiScale);
                tile.LaunchClicked += OnLaunchApp;
                tile.UpdateClicked += OnInstallOrUpdateApp;
                tile.FolderClicked += delegate(SuiteApp ap)
                {
                    if (!string.IsNullOrEmpty(ap.LocalDir) && Directory.Exists(ap.LocalDir))
                        try { Process.Start("explorer.exe", "\"" + ap.LocalDir + "\""); } catch { }
                };
                tile.SiteClicked += delegate(SuiteApp ap)
                {
                    string u = !string.IsNullOrEmpty(ap.SiteUrl) ? ap.SiteUrl : ("https://github.com/" + GitHubClient.OWNER + "/" + ap.RepoName);
                    try { Process.Start(new ProcessStartInfo(u) { UseShellExecute = true }); } catch { }
                };
                tile.InfoClicked += OnShowAppInfo;
                tile.UninstallClicked += OnUninstallApp;
                tile.RefreshTile(_dark);
                _tiles.Add(tile);
                _grid.Controls.Add(tile);
                if (tile.App.Featured) _grid.Controls.SetChildIndex(tile, 0);
                anyNew = true;
            }
            _grid.ResumeLayout(anyNew);
            if (anyNew) LayoutGridPadding();
        }



        private void EnsureStandaloneShortcuts(bool force)
        {
            try
            {
                string marker = Path.Combine(_suiteRoot, ".nillyhub_shortcuts_v1");
                if (!force && File.Exists(marker)) return;

                string curExe = Application.ExecutablePath;
                if (string.IsNullOrEmpty(curExe) || !File.Exists(curExe)) return;

                string targetExe = curExe;
                string lower = curExe.ToLowerInvariant();
                bool transientLocation = lower.Contains("\\downloads\\") || lower.Contains("\\temp\\") || lower.Contains("\\appdata\\local\\temp\\");
                if (transientLocation)
                {
                    string hubDir = Path.Combine(_suiteRoot, "NillyHub");
                    Directory.CreateDirectory(hubDir);
                    string stableExe = Path.Combine(hubDir, "NillyHub.exe");
                    if (!string.Equals(curExe, stableExe, StringComparison.OrdinalIgnoreCase))
                    {
                        try { File.Copy(curExe, stableExe, true); } catch { }
                    }
                    if (File.Exists(stableExe)) targetExe = stableExe;
                }

                string desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "NillyHub.lnk");
                string startDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Nilly graphics");
                Directory.CreateDirectory(startDir);
                string startLnk = Path.Combine(startDir, "NillyHub.lnk");

                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType != null)
                {
                    object shell = Activator.CreateInstance(shellType);
                    try
                    {
                        string[] targets = new string[] { desktopLnk, startLnk };
                        for (int i = 0; i < targets.Length; i++)
                        {
                            if (!force && File.Exists(targets[i])) continue;
                            object sc = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { targets[i] });
                            Type scType = sc.GetType();
                            scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { targetExe });
                            scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { Path.GetDirectoryName(targetExe) });
                            scType.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { "NillyHub — 19 Δωρεάν Εργαλεία Windows (Nilly graphics · nillygraphics.com)" });
                            scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { targetExe + ",0" });
                            scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
                            Marshal.FinalReleaseComObject(sc);
                        }
                    }
                    finally { Marshal.FinalReleaseComObject(shell); }
                }

                try { File.WriteAllText(marker, targetExe, Encoding.UTF8); } catch { }
                Native.NotifyShellIconsChanged();
            }
            catch { }
        }

        private void LoadInstantCache()
        {
            // Merge bundled and last-known public data before drawing the cards.
            try
            {
                string localCat = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "catalog.json");
                if (File.Exists(localCat))
                {
                    SuiteCatalog.MergeCatalogJson(_apps, File.ReadAllText(localCat, Encoding.UTF8), _suiteRoot, ref _suiteSizeLabel);
                }
                else
                {
                    string embeddedCat = SuiteCatalog.ReadEmbeddedCatalogJson();
                    if (!string.IsNullOrEmpty(embeddedCat))
                        SuiteCatalog.MergeCatalogJson(_apps, embeddedCat, _suiteRoot, ref _suiteSizeLabel);
                }
            }
            catch { }
            SignedReleaseIndex cached = GitHubClient.LoadCachedReleaseIndex(_suiteRoot);
            if (cached != null)
            {
                string catJson = GitHubClient.LoadCachedCatalogJson(_suiteRoot, cached);
                if (!string.IsNullOrEmpty(catJson))
                    SuiteCatalog.MergeCatalogJson(_apps, catJson, _suiteRoot, ref _suiteSizeLabel);
                ApplyPublicReleases(cached.Releases);
            }
        }

        private AkButton MkPill(string txt, int w, AkKind kind, AkIcon icon, EventHandler onClick)
        {
            AkButton b = new AkButton();
            b.Kind = kind;
            b.Icon = icon;
            b.Text = txt; b.Width = Px(w); b.Height = Px(28);
            b.Radius = Px(10);
            b.VisualScale = _uiScale;
            b.Font = FontPill;
            b.Margin = new Padding(3, 1, 3, 0);
            b.Click += onClick;
            return b;
        }

        private void ToggleSuiteTheme()
        {
            _dark = !_dark;
            SaveSuiteDark(_dark);
            ApplyTheme();
        }

        private void ShowAccountMenu()
        {
            if (_accountMenu != null) { _accountMenu.Close(); return; }
            SyncAccountState(false);
            ContextMenuStrip menu = HubMenuColors.CreateMenu(_dark, FontPill);
            _accountMenu = menu;
            Color orange = _dark ? Color.FromArgb(252, 150, 31) : Color.FromArgb(165, 76, 0);
            ToolStripMenuItem header = new ToolStripMenuItem(_signed ? "Nilly Graphics   ·   Συνδεδεμένος" : "Nilly Graphics   ·   Επισκέπτης");
            header.ForeColor = orange;
            header.Click += delegate { BeginInvoke((Action)OpenAccountDialog); };
            menu.Items.Add(header);
            menu.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem manage = new ToolStripMenuItem(_signed ? "Ο λογαριασμός μου" : "Σύνδεση / Εγγραφή");
            manage.Click += delegate { BeginInvoke((Action)OpenAccountDialog); };
            menu.Items.Add(manage);
            ToolStripMenuItem theme = new ToolStripMenuItem(_dark ? "Φωτεινό θέμα" : "Σκούρο θέμα");
            theme.Click += delegate { ToggleSuiteTheme(); };
            menu.Items.Add(theme);
            foreach (ToolStripItem item in menu.Items)
                if (!(item is ToolStripSeparator)) item.Padding = new Padding(Px(10), Px(8), Px(10), Px(8));
            menu.Closed += delegate
            {
                _accountMenu = null;
                HubMenuColors.ReleaseAfterClose(menu, this, delegate
                {
                    if (!IsDisposed && !Disposing && _accountMenu == null && _account.Visible) _account.Focus();
                });
            };
            menu.Show(_account, new Point(_account.Width, _account.Height + Px(4)), ToolStripDropDownDirection.BelowLeft);
        }

        private void OpenAccountDialog()
        {
            if (IsDisposed || Disposing) return;
            bool wasSigned = _signed;
            try
            {
                string root = Directory.CreateDirectory(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NillyHub")).FullName;
                using (var dialogLock = new FileStream(Path.Combine(root, "account-dialog.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
                {
                    string stored = HubIdentity.Load();
                    if (stored == "" && HubIdentity.Remembered) HubIdentity.Forget();
                    using (var dialog = new AccountDialog(_dark, _uiScale, stored, delegate(string value, string scope)
                    {
                        if (value == "") HubIdentity.Forget(); else HubIdentity.Remember(value, scope);
                    }, HubIdentity.Post))
                    {
                        dialog.ShowDialog(this);
                    }
                }
            }
            catch (IOException)
            {
                MessageBox.Show(this, "Το παράθυρο λογαριασμού είναι ήδη ανοιχτό σε άλλη εφαρμογή Nilly.", "NillyHub");
            }
            catch (UnauthorizedAccessException)
            {
                MessageBox.Show(this, "Δεν υπάρχει πρόσβαση στο τοπικό προφίλ.", "NillyHub");
            }
            SyncAccountState(true);
            if (!wasSigned && _signed) _lblStatus.Text = "✓ Συνδεδεμένος — ισχύει αυτόματα σε όλη τη Nilly Suite.";
            else if (wasSigned && !_signed) _lblStatus.Text = "Αποσυνδέθηκες από τη Nilly Suite.";
            Native.TrimWorkingSet();
        }

        private void PollSharedSession()
        {
            long stamp = HubIdentity.SessionStamp;
            if (stamp != _lastSessionStamp) SyncAccountState(true);
        }

        private void SyncAccountState(bool refreshTheme)
        {
            _lastSessionStamp = HubIdentity.SessionStamp;
            bool nowSigned = HubIdentity.Load() != "";
            bool changed = nowSigned != _signed;
            _signed = nowSigned;
            if (_account != null)
            {
                _account.Active = _signed;
                _account.AccessibleName = _signed ? "Ο λογαριασμός μου (Συνδεδεμένος)" : "Σύνδεση / Εγγραφή";
                _account.Hint = _signed
                    ? "Συνδεδεμένος · Κοινός λογαριασμός σε όλη τη Nilly Suite"
                    : "Σύνδεση / Εγγραφή · Ισχύει αυτόματα σε όλη τη Nilly Suite";
                _account.Invalidate();
            }
            if (refreshTheme || changed) SyncTheme();
        }

        private string themeOwner="";
        private bool ReadSuiteDark(bool fallback) { return SuitePreferences.Theme(ref themeOwner,null,fallback); }
        private void SaveSuiteDark(bool dark) { SuitePreferences.Theme(ref themeOwner,dark,dark); }
        private void SyncTheme()
        {
            string previous=themeOwner;
            bool next=ReadSuiteDark(_dark);
            if (previous!=themeOwner || next!=_dark) { _dark=next; ApplyTheme(); LayoutResponsiveFooter(); }
        }

        public void ApplyTheme()
        {
            Native.SetDarkTitlebar(Handle, _dark);
            Color bgMain = _dark ? Color.FromArgb(20, 21, 25) : Color.FromArgb(248, 249, 250);
            Color bgTop = _dark ? Color.FromArgb(30, 32, 39) : Color.White;
            Color fgMain = _dark ? Color.FromArgb(242, 244, 247) : Color.FromArgb(26, 29, 33);
            Color fgMuted = _dark ? Color.FromArgb(160, 171, 192) : Color.FromArgb(95, 104, 116);
            Color orange = _dark ? Color.FromArgb(252, 150, 31) : Color.FromArgb(224, 118, 12);

            BackColor = bgMain;
            _grid.BackColor = bgMain;
            Native.SetDarkScrollbars(_grid, _dark);
            _header.BackColor = bgTop;
            _footer.BackColor = bgTop;
            _lblTitle.ForeColor = fgMain;
            _lblCount.ForeColor = fgMuted;
            _lblStatus.ForeColor = fgMuted;
            _lblCredit.ForeColor = orange;
            if (_emptyGrid != null) _emptyGrid.ForeColor = fgMuted;
            _txtSearch.BackColor = _dark ? Color.FromArgb(14, 15, 19) : Color.White;
            _txtSearch.ForeColor = fgMain;
            _btnTheme.Icon = _dark ? AkIcon.Sun : AkIcon.Moon;

            foreach (AkButton b in new AkButton[] { _btnCheck, _btnWinSwap, _btnTheme, _btnFAll, _btnFInst, _btnFUpd, _btnSuiteAll, _btnHubUpd, _btnMore, _account })
            { b.Dark = _dark; b.Invalidate(); }
            StyleSuiteAllBtn();
            StylePills();
            _header.Invalidate();
            _footer.Invalidate();
            for (int i = 0; i < _tiles.Count; i++) _tiles[i].RefreshTile(_dark);
        }

        private void StyleSuiteAllBtn()
        {
            int missing = 0, upd = 0;
            for (int i = 0; i < _apps.Count; i++)
            {
                if (!_apps[i].IsInstalled && _apps[i].FoundOnGitHub) missing++;
                else if (_apps[i].HasUpdate) upd++;
            }
            if (upd > 0 && missing > 0)
            {
                _btnSuiteAll.Text = "Εγκατάσταση (" + (missing + upd) + ")";
                _btnSuiteAll.Kind = AkKind.Primary;
                _btnSuiteAll.Icon = AkIcon.Download;
                _btnSuiteAll.Enabled = true;
            }
            else if (missing > 0)
            {
                _btnSuiteAll.Text = "Εγκατάσταση σουίτας";
                _btnSuiteAll.Kind = AkKind.AccentOutline;
                _btnSuiteAll.Icon = AkIcon.Download;
                _btnSuiteAll.Enabled = true;
            }
            else if (upd > 0)
            {
                _btnSuiteAll.Text = "Ενημέρωση (" + upd + ")";
                _btnSuiteAll.Kind = AkKind.Primary;
                _btnSuiteAll.Icon = AkIcon.Download;
                _btnSuiteAll.Enabled = true;
            }
            else
            {
                _btnSuiteAll.Text = "Διαχείριση σουίτας";
                _btnSuiteAll.Kind = AkKind.AccentOutline;
                _btnSuiteAll.Icon = AkIcon.Swap;
                _btnSuiteAll.Enabled = true;
            }
            _btnSuiteAll.Dark = _dark;
            _btnSuiteAll.Invalidate();
        }

        private void StylePills()
        {
            _btnFAll.Active = (_filterMode == "all");
            _btnFInst.Active = (_filterMode == "installed");
            _btnFUpd.Active = (_filterMode == "updates");
            _btnFAll.TabStop = _btnFAll.Active;
            _btnFInst.TabStop = _btnFInst.Active;
            _btnFUpd.TabStop = _btnFUpd.Active;
            foreach (AkButton button in new[] { _btnFAll, _btnFInst, _btnFUpd })
                button.AccessibleDescription = button.Active ? "Ενεργό φίλτρο" : "Φίλτρο εφαρμογών";
            _btnFAll.Dark = _dark; _btnFInst.Dark = _dark; _btnFUpd.Dark = _dark;
            _btnFAll.Invalidate(); _btnFInst.Invalidate(); _btnFUpd.Invalidate();
        }

        private void ApplyFilters(bool refreshTiles = true)
        {
            string q = (_txtSearch.Text ?? "").Trim();
            int inst = 0, upd = 0, matches = 0;

            _grid.SuspendLayout();
            for (int i = 0; i < _tiles.Count; i++)
            {
                SquareAppTile tile = _tiles[i];
                SuiteApp a = tile.App;
                if (a.IsInstalled) inst++;
                if (a.HasUpdate) upd++;

                bool show = true;
                if (_filterMode == "installed" && !a.IsInstalled) show = false;
                else if (_filterMode == "updates" && !a.HasUpdate) show = false;
                else if (q.Length > 0 &&
                         a.DisplayName.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0 &&
                         a.ShortTag.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0 &&
                         a.Description.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0)
                    show = false;

                if (tile.Visible != show) tile.Visible = show;
                if (show) matches++;
                if (refreshTiles) tile.RefreshTile(_dark);
            }
            SetEmptyGrid(matches == 0, q.Length != 0);
            _grid.ResumeLayout(true);
            LayoutGridPadding();
            if (!refreshTiles) _grid.AutoScrollPosition = Point.Empty;

            string hubVer = GitHubClient.NormalizeVersionTag(Assembly.GetExecutingAssembly().GetName().Version.ToString()) ?? "v1.6";
            _lblCount.Text = hubVer + " · " + inst + "/" + _apps.Count + " τοπικά";
            _btnFAll.Text = "Όλα (" + _apps.Count + ")";
            _btnFInst.Text = "Τοπικά (" + inst + ")";
            _btnFUpd.Text = upd > 0 ? ("Ενημερώσεις (" + upd + ")") : "Ενημερώσεις";
            StyleSuiteAllBtn();
        }

        private void SetEmptyGrid(bool empty, bool searching)
        {
            if (empty && _emptyGrid == null)
            {
                _emptyGrid = new Label
                {
                    Font = FontInput, ForeColor = _lblStatus.ForeColor,
                    Height = Px(56), Margin = Padding.Empty, Padding = new Padding(Px(8)),
                    UseMnemonic = false, TextAlign = ContentAlignment.MiddleLeft
                };
                _grid.Controls.Add(_emptyGrid);
            }
            if (_emptyGrid == null) return;
            if (empty)
            {
                _emptyGrid.Width = Math.Max(1, Math.Min(Px(380), _grid.ClientSize.Width - _grid.Padding.Horizontal));
                _emptyGrid.Text = searching ? "Δεν βρέθηκαν εφαρμογές. Δοκίμασε άλλη αναζήτηση." :
                    _filterMode == "updates" ? "Δεν εμφανίζονται διαθέσιμες ενημερώσεις. Πάτησε Sync για έλεγχο." :
                    "Δεν βρέθηκαν εγκατεστημένες εφαρμογές. Άνοιξε Όλα για να δεις τη σουίτα.";
            }
            _emptyGrid.Visible = empty;
        }

        private void OnShowAppInfo(SuiteApp app)
        {
            using (AppCompareDialog dlg = new AppCompareDialog(app, _suiteRoot, _dark, _uiScale,
                delegate(SuiteApp a)
                {
                    if (a.IsInstalled) OnLaunchApp(a);
                    else if (a.FoundOnGitHub) OnInstallOrUpdateApp(a);
                },
                delegate(SuiteApp a)
                {
                    string u = !string.IsNullOrEmpty(a.SiteUrl) ? a.SiteUrl : ("https://github.com/" + GitHubClient.OWNER + "/" + a.RepoName);
                    try { Process.Start(new ProcessStartInfo(u) { UseShellExecute = true }); } catch { }
                }))
            {
                dlg.ShowDialog(this);
            }
        }

        private void OpenWindowsSwitchWizard()
        {
            using (WindowsSwitchDialog dialog = new WindowsSwitchDialog(_dark, _suiteRoot, _uiScale))
                dialog.ShowDialog(this);
        }

        private void OnUninstallApp(SuiteApp app)
        {
            if (!app.IsInstalled || app.Busy || string.IsNullOrEmpty(app.LocalDir)) return;
            if (Directory.Exists(Path.Combine(app.LocalDir, ".git")))
            {
                MessageBox.Show(this,
                    "Το " + app.DisplayName + " βρίσκεται σε φάκελο Git/ανάπτυξης (" + app.LocalDir + ") και δεν διαγράφεται αυτόματα για προστασία του κώδικά σου.",
                    "NillyHub", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            DialogResult dr = MessageBox.Show(this,
                "Απεγκατάσταση του " + app.DisplayName + ";\r\nΦάκελος: " + app.LocalDir,
                "Απεγκατάσταση — NillyHub", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (dr != DialogResult.Yes) return;

            try
            {
                if (!string.IsNullOrEmpty(app.ProcessName))
                {
                    Process[] ps = Process.GetProcessesByName(app.ProcessName);
                    int cnt = ps.Length;
                    for (int i = 0; i < cnt; i++) ps[i].Dispose();
                    if (cnt > 0)
                    {
                        MessageBox.Show(this, "Κλείσε πρώτα το " + app.DisplayName + " πριν την απεγκατάσταση.", "NillyHub", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                }
                string unPs1 = Path.Combine(app.LocalDir, "Uninstall_" + Path.GetFileNameWithoutExtension(app.LaunchFile) + ".ps1");
                if (File.Exists(unPs1))
                {
                    ProcessStartInfo psi = new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -File \"" + unPs1 + "\" -Silent");
                    psi.WorkingDirectory = app.LocalDir;
                    psi.UseShellExecute = false;
                    psi.CreateNoWindow = true;
                    using (Process p = Process.Start(psi)) { if (p != null) p.WaitForExit(30000); }
                }
                string suiteRootFull = Path.GetFullPath(_suiteRoot).TrimEnd('\\') + "\\";
                string appDirFull = Path.GetFullPath(app.LocalDir).TrimEnd('\\') + "\\";
                if (appDirFull.StartsWith(suiteRootFull, StringComparison.OrdinalIgnoreCase) && Directory.Exists(app.LocalDir))
                {
                    Directory.Delete(app.LocalDir, true);
                }
                SuiteCatalog.RefreshLocalState(app, _suiteRoot);
                ApplyFilters();
                _lblStatus.Text = "Απεγκαταστάθηκε το " + app.DisplayName + ".";
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Αδυναμία απεγκατάστασης " + app.DisplayName + ":\r\n" + ex.Message, "NillyHub", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OnLaunchApp(SuiteApp app)
        {
            if (app == null) return;
            if (app.Busy)
            {
                _lblStatus.Text = "Ενημερώνεται το " + app.DisplayName + " — περίμενε να ολοκληρωθεί...";
                return;
            }
            if (!app.IsInstalled || string.IsNullOrEmpty(app.LocalLaunchPath) || !File.Exists(app.LocalLaunchPath))
            {
                SuiteCatalog.RefreshLocalState(app, _suiteRoot);
                RefreshSingleTile(app);
            }
            if (!app.IsInstalled || string.IsNullOrEmpty(app.LocalLaunchPath) || !File.Exists(app.LocalLaunchPath))
            {
                _lblStatus.Text = "Δεν βρέθηκε το " + app.DisplayName + " — πάτα ↓ για εγκατάσταση.";
                return;
            }
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(app.LocalLaunchPath);
                psi.WorkingDirectory = Path.GetDirectoryName(app.LocalLaunchPath);
                psi.UseShellExecute = true;
                Process.Start(psi);
                _lblStatus.Text = "Άνοιξε το " + app.DisplayName + ".";
                Native.TrimWorkingSet();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Αδυναμία εκκίνησης " + app.DisplayName + ":\r\n" + ex.Message, "NillyHub", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void CheckGitHubUpdatesAsync(bool forceManual)
        {
            if (_checking) return;
            _checking = true;
            _btnCheck.Enabled = false;
            _lblStatus.Text = "Συγχρονισμός με github.com/" + GitHubClient.OWNER + "...";

            Thread th = new Thread(delegate()
            {
                SignedReleaseIndex verifiedIndex = null;
                string liveCatalogJson = null;
                try
                {
                    verifiedIndex = GitHubClient.FetchReleaseIndex(_suiteRoot, !forceManual);
                    liveCatalogJson = GitHubClient.FetchLiveCatalogJson(_suiteRoot, !forceManual, verifiedIndex);
                }
                catch { }
                bool fullySynced = liveCatalogJson != null && verifiedIndex != null;
                if (verifiedIndex == null) verifiedIndex = GitHubClient.LoadCachedReleaseIndex(_suiteRoot);
                Dictionary<string, PublicRelease> releases = verifiedIndex == null ? null : verifiedIndex.Releases;
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        _checking = false;
                        _btnCheck.Enabled = true;
                        if (!string.IsNullOrEmpty(liveCatalogJson))
                        {
                            SuiteCatalog.MergeCatalogJson(_apps, liveCatalogJson, _suiteRoot, ref _suiteSizeLabel);
                        }
                        foreach (SuiteApp app in _apps)
                            if (!app.Busy) SuiteCatalog.RefreshLocalState(app, _suiteRoot);
                        if (releases != null) ApplyPublicReleases(releases);
                        EnsureTilesForAllApps();
                        ApplyFilters();
                        int upd = 0, available = 0;
                        foreach (SuiteApp app in _apps)
                        {
                            if (app.HasUpdate) upd++;
                            if (!app.IsInstalled && app.FoundOnGitHub) available++;
                        }
                        _lblStatus.Text = fullySynced
                            ? string.Format("{0} για εγκατάσταση · {1} ενημερώσεις", available, upd)
                            : "Δεν ολοκληρώθηκε ο συγχρονισμός · εμφανίζονται τα τελευταία διαθέσιμα στοιχεία.";
                        if (releases != null && liveCatalogJson != null) FetchMissingIconsAsync();
                        Native.TrimWorkingSet();
                    });
                }
                catch { }
            });
            th.IsBackground = true;
            th.Start();
        }

        private void FetchMissingIconsAsync()
        {
            List<SuiteApp> snapshot = new List<SuiteApp>(_apps);
            Thread th = new Thread(delegate()
            {
                for (int i = 0; i < snapshot.Count; i++)
                {
                    SuiteApp a = snapshot[i];
                    if (!a.FoundOnGitHub) continue;
                    if (a.IsInstalled && !string.IsNullOrEmpty(a.LocalDir) && File.Exists(Path.Combine(a.LocalDir, a.IconFile)))
                        continue;
                    if (GitHubClient.EnsureRemoteIconCached(a, _suiteRoot))
                    {
                        SuiteApp updated = a;
                        try { BeginInvoke((Action)delegate { RefreshSingleTile(updated); }); } catch { }
                    }
                }
            });
            th.IsBackground = true;
            th.Start();
        }

        private void RunHubSelfUpdate()
        {
            if (_hubUpdating || string.IsNullOrEmpty(_hubUpdTag)) return;
            DialogResult dr = MessageBox.Show(this,
                "Διαθέσιμη νέα έκδοση NillyHub (" + _hubUpdTag + ")!\r\nΘες αυτόματη επαληθευμένη (SHA-256) ενημέρωση & επανεκκίνηση;",
                "Ενημέρωση NillyHub — Nilly graphics", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (dr != DialogResult.Yes) return;

            _hubUpdating = true;
            _btnHubUpd.Enabled = false;
            _btnHubUpd.Text = "Ενημέρωση...";
            string tag = _hubUpdTag;
            string curExe = Application.ExecutablePath;
            int myPid = Process.GetCurrentProcess().Id;

            Thread th = new Thread(delegate()
            {
                string temp = Path.Combine(Path.GetTempPath(), "NillyHub-SelfUpd-" + Guid.NewGuid().ToString("N"));
                try
                {
                    Directory.CreateDirectory(temp);
                    string zip = Path.Combine(temp, "nillyhub.zip");
                    string pkg = Path.Combine(temp, "pkg");
                    Directory.CreateDirectory(pkg);

                    string freshTag;
                    GitHubClient.DownloadVerifiedRelease("nillyhub", zip, delegate(string m)
                    {
                        try { BeginInvoke((Action)delegate { _lblStatus.Text = "NillyHub: " + m; }); } catch { }
                    }, Assembly.GetExecutingAssembly().GetName().Version.ToString(), out freshTag);
                    if (!string.IsNullOrEmpty(freshTag)) tag = freshTag;
                    SuiteCatalog.ExtractZipSmart(zip, pkg);

                    string srcCs = Path.Combine(pkg, @"desktop\NillyHub.cs");
                    string prebuiltExe = Path.Combine(pkg, "NillyHub.exe");
                    string newExe = Path.Combine(temp, "NillyHub.new.exe");

                    if (File.Exists(srcCs))
                    {
                        string csc = @"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe";
                        if (!File.Exists(csc)) csc = @"C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe";
                        if (!File.Exists(csc)) throw new FileNotFoundException("Δεν βρέθηκε ο C# compiler (.NET Framework 4.x).");

                        BeginInvoke((Action)delegate { _lblStatus.Text = "Μεταγλώττιση NillyHub " + tag + "..."; });
                        string ico = Path.Combine(pkg, "NillyHub.ico");
                        string cat = Path.Combine(pkg, "catalog.json");
                        string args = "/noconfig /nologo /target:winexe /optimize+ /utf8output /platform:anycpu /out:\"" + newExe + "\" " +
                                      "/r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll " +
                                      "/r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:System.Security.dll " +
                                      (File.Exists(ico) ? ("/win32icon:\"" + ico + "\" /resource:\"" + ico + "\",NillyHub.ico ") : "") +
                                      (File.Exists(cat) ? ("/resource:\"" + cat + "\",catalog.json ") : "") +
                                      "\"" + srcCs + "\"";

                        ProcessStartInfo cpsi = new ProcessStartInfo(csc, args);
                        cpsi.UseShellExecute = false;
                        cpsi.CreateNoWindow = true;
                        using (Process cp = Process.Start(cpsi))
                        {
                            if (cp == null || !cp.WaitForExit(60000) || cp.ExitCode != 0 || !File.Exists(newExe))
                                throw new InvalidOperationException("Αποτυχία μεταγλώττισης της νέας έκδοσης NillyHub.");
                        }
                    }
                    else if (File.Exists(prebuiltExe))
                    {
                        File.Copy(prebuiltExe, newExe, true);
                    }
                    else
                    {
                        throw new FileNotFoundException("Λείπει το NillyHub.exe ή το desktop\\NillyHub.cs από το πακέτο.");
                    }

                    // Write hidden atomic swapper script that runs right after this process exits cleanly
                    string swapPs1 = Path.Combine(temp, "swap.ps1");
                    string script =
                        "param($p,$src,$dst,$pkgDir,$tmp)\r\n" +
                        "for($i=0;$i -lt 50;$i++){ if(-not (Get-Process -Id $p -ErrorAction SilentlyContinue)){break}; Start-Sleep -Milliseconds 150 }\r\n" +
                        "$dstDir = Split-Path -Parent $dst\r\n" +
                        "for($k=0;$k -lt 5;$k++){ try { Copy-Item -LiteralPath $src -Destination $dst -Force -ErrorAction Stop; break } catch { Start-Sleep -Milliseconds 300 } }\r\n" +
                        "foreach($f in @('catalog.json','TERMS_AND_LICENSE.txt','NillyHub.ico')){ $sf = Join-Path $pkgDir $f; if(Test-Path $sf){ Copy-Item -LiteralPath $sf -Destination (Join-Path $dstDir $f) -Force -ErrorAction SilentlyContinue } }\r\n" +
                        "Start-Process -FilePath $dst -WorkingDirectory $dstDir\r\n" +
                        "Start-Sleep -Milliseconds 400\r\n" +
                        "Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue\r\n";
                    File.WriteAllText(swapPs1, script, Encoding.UTF8);

                    ProcessStartInfo spsi = new ProcessStartInfo("powershell.exe",
                        "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + swapPs1 + "\" " +
                        myPid + " \"" + newExe + "\" \"" + curExe + "\" \"" + pkg + "\" \"" + temp + "\"");
                    spsi.UseShellExecute = false;
                    spsi.CreateNoWindow = true;
                    Process.Start(spsi);

                    BeginInvoke((Action)delegate { Application.Exit(); });
                }
                catch (Exception ex)
                {
                    try { Directory.Delete(temp, true); } catch { }
                    try
                    {
                        BeginInvoke((Action)delegate
                        {
                            _hubUpdating = false;
                            _btnHubUpd.Enabled = true;
                            _btnHubUpd.Text = "⬆ NillyHub " + tag;
                            _lblStatus.Text = "Αποτυχία ενημέρωσης NillyHub.";
                            MessageBox.Show(this, "Αδυναμία ενημέρωσης NillyHub:\r\n" + ex.Message, "NillyHub", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        });
                    }
                    catch { }
                }
            });
            th.IsBackground = true;
            th.Start();
        }

        private void ApplyPublicReleases(Dictionary<string, PublicRelease> releases)
        {
            SuiteCatalog.ApplyReleaseIndex(_apps, releases);
            if (_hubUpdating) return;
            PublicRelease hub;
            Version remote;
            bool newer = releases.TryGetValue("nillyhub", out hub) &&
                GitHubClient.TryParseTagVersion(hub.Tag, out remote) &&
                remote > Assembly.GetExecutingAssembly().GetName().Version;
            _hubUpdTag = newer ? hub.Tag : null;
            _btnHubUpd.Text = newer ? "NillyHub " + _hubUpdTag : "Hub Update";
            _btnHubUpd.Visible = newer;
        }

        private void OnInstallOrUpdateApp(SuiteApp app)
        {
            if (app.Busy) return;
            app.Busy = true;
            RefreshSingleTile(app);
            Thread th = new Thread(delegate()
            {
                string err = null;
                try
                {
                    SuiteCatalog.InstallOrUpdate(app, delegate(string msg)
                    {
                        try { BeginInvoke((Action)delegate { _lblStatus.Text = msg; }); } catch { }
                    });
                }
                catch (Exception ex) { err = ex.Message; }
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        SuiteCatalog.RefreshLocalState(app, _suiteRoot);
                        app.Busy = false;
                        ApplyFilters();
                        if (err != null)
                        {
                            _lblStatus.Text = "Σφάλμα: " + app.DisplayName;
                            MessageBox.Show(this, "Αδυναμία ενημέρωσης " + app.DisplayName + ":\r\n" + err, "NillyHub", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        }
                        else _lblStatus.Text = "✓ Έτοιμο & ενημερωμένο: " + app.DisplayName;
                        Native.TrimWorkingSet();
                    });
                }
                catch { }
            });
            th.IsBackground = true;
            th.Start();
        }

        private void InstallOrUpdateFullSuite()
        {
            List<SuiteApp> queue = new List<SuiteApp>();
            for (int i = 0; i < _apps.Count; i++)
            {
                SuiteApp a = _apps[i];
                if (!a.Busy && a.FoundOnGitHub && (!a.IsInstalled || a.HasUpdate))
                    queue.Add(a);
            }

            bool doInstallSuite, doOpenWinSwap;
            using (SuiteInstallDialog dlg = new SuiteInstallDialog(_dark, _uiScale, _suiteSizeLabel, queue.Count))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                doInstallSuite = dlg.InstallSuite;
                doOpenWinSwap = dlg.OpenWindowsSettings;
            }

            if (!doInstallSuite)
            {
                if (doOpenWinSwap) OpenWindowsSwitchWizard();
                return;
            }

            _btnSuiteAll.Enabled = false;
            bool openSwapAfter = doOpenWinSwap;
            Thread th = new Thread(delegate()
            {
                int ok = 0;
                List<string> failed = new List<string>();
                for (int i = 0; i < queue.Count; i++)
                {
                    SuiteApp a = queue[i];
                    a.Busy = true;
                    try { BeginInvoke((Action)delegate { RefreshSingleTile(a); }); } catch { }
                    try
                    {
                        SuiteCatalog.InstallOrUpdate(a, delegate(string msg)
                        {
                            try { BeginInvoke((Action)delegate { _lblStatus.Text = string.Format("[{0}/{1}] {2}", i + 1, queue.Count, msg); }); } catch { }
                        });
                        ok++;
                    }
                    catch (Exception ex)
                    {
                        failed.Add(a.DisplayName + ": " + ex.Message);
                    }
                    a.Busy = false;
                    SuiteCatalog.RefreshLocalState(a, _suiteRoot);
                }
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        ApplyFilters();
                        _lblStatus.Text = string.Format("✓ Ολοκληρώθηκε η Σουίτα ({0}/{1} εργαλεία έτοιμα)!", ok, queue.Count);
                        if (failed.Count > 0)
                        {
                            MessageBox.Show(this,
                                "Ολοκληρώθηκαν " + ok + "/" + queue.Count + " εργαλεία.\r\n\r\nΑποτυχίες:\r\n• " + string.Join("\r\n• ", failed.ToArray()),
                                "NillyHub — Αναφορά Σουίτας", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        }
                        Native.TrimWorkingSet();
                        if (openSwapAfter) OpenWindowsSwitchWizard();
                    });
                }
                catch { }
            });
            th.IsBackground = true;
            th.Start();
        }

        private void RefreshSingleTile(SuiteApp app)
        {
            for (int i = 0; i < _tiles.Count; i++)
                if (_tiles[i].App == app) { _tiles[i].RefreshTile(_dark); break; }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_hubLogoBmp != null) { _hubLogoBmp.Dispose(); _hubLogoBmp = null; }
                if (Icon != null) { Icon.Dispose(); }
                if (_hIconBig != IntPtr.Zero) { Native.DestroyIcon(_hIconBig); _hIconBig = IntPtr.Zero; }
                if (_hIconSmall != IntPtr.Zero) { Native.DestroyIcon(_hIconSmall); _hIconSmall = IntPtr.Zero; }
                _sharedTip.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            try { Native.SetProcessDPIAware(); } catch { }
            Native.SetAppUserModelId("NillyGraphics.NillyHub");
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            if (args != null && args.Length > 0 && args[0].Equals("--test-smoke", StringComparison.OrdinalIgnoreCase))
                return RunSmokeTest(args.Length > 1 ? args[1] : null, args.Length > 2 ? args[2] : null);

            bool createdNew;
            using (Mutex m = new Mutex(true, "Local\\NillyHub_SingleInstance_v1", out createdNew))
            {
                if (!createdNew)
                {
                    Process self = Process.GetCurrentProcess();
                    Process[] ps = Process.GetProcessesByName(self.ProcessName);
                    int myId = self.Id;
                    try
                    {
                        for (int i = 0; i < ps.Length; i++)
                        {
                            if (ps[i].Id != myId && ps[i].MainWindowHandle != IntPtr.Zero)
                            {
                                Native.ShowWindow(ps[i].MainWindowHandle, Native.SW_RESTORE);
                                Native.SetForegroundWindow(ps[i].MainWindowHandle);
                                break;
                            }
                        }
                    }
                    finally
                    {
                        for (int i = 0; i < ps.Length; i++) ps[i].Dispose();
                    }
                    return 0;
                }
                Application.Run(new MainForm(false));
            }
            return 0;
        }

        private static int RunSmokeTest(string logPath, string previewPngPath)
        {
            StringBuilder sb = new StringBuilder();
            try
            {
                string root = SuiteCatalog.DetectSuiteRoot();
                List<SuiteApp> apps = SuiteCatalog.BuildBundledCatalog();
                int localFound = 0, crispIcons = 0;
                for (int i = 0; i < apps.Count; i++)
                {
                    SuiteCatalog.RefreshLocalState(apps[i], root);
                    if (apps[i].IsInstalled) localFound++;
                    using (Bitmap bmp = IconLoader.LoadCrispIcon(Path.Combine(apps[i].LocalDir, apps[i].IconFile), 56))
                        if (bmp != null) crispIcons++;
                }
                sb.AppendLine("LOCAL_INSTALLED=" + localFound + "/" + apps.Count);
                sb.AppendLine("CRISP_PNG_ICONS=" + crispIcons);

                int ghCount = 0;
                try { ghCount = GitHubClient.FetchReleaseIndex(root, true).Releases.Count; } catch { }
                sb.AppendLine("PUBLIC_RELEASES=" + ghCount);

                using (MainForm f = new MainForm(true))
                {
                    f.Show();
                    Application.DoEvents();
                    Native.TrimWorkingSet();
                    if (!string.IsNullOrEmpty(previewPngPath))
                    {
                        using (Bitmap shot = new Bitmap(f.Width, f.Height))
                        {
                            f.DrawToBitmap(shot, new Rectangle(0, 0, f.Width, f.Height));
                            shot.Save(previewPngPath, System.Drawing.Imaging.ImageFormat.Png);
                        }
                    }
                    long ramMb = Process.GetCurrentProcess().WorkingSet64 / (1024 * 1024);
                    sb.AppendLine("WINDOW_OPENED_OK=" + f.IsHandleCreated);
                    sb.AppendLine("WORKING_SET_MB=" + ramMb);
                    f.Close();
                }
                sb.AppendLine("SMOKE_RESULT=PASS");
            }
            catch (Exception ex)
            {
                sb.AppendLine("SMOKE_RESULT=FAIL");
                sb.AppendLine(ex.ToString());
                if (!string.IsNullOrEmpty(logPath)) File.WriteAllText(logPath, sb.ToString(), Encoding.UTF8);
                return 1;
            }
            if (!string.IsNullOrEmpty(logPath)) File.WriteAllText(logPath, sb.ToString(), Encoding.UTF8);
            return 0;
        }
    }

    // ========================================================================
    // ARIAKIT-INSPIRED MINIMAL VECTOR UI KIT (Zero DLLs · 1.5px Stroke Icons)
    // ========================================================================
    internal enum AkKind { Primary, Secondary, Ghost, Tab, AccentOutline, Danger, Avatar }

    internal sealed class HubMenuColors : ProfessionalColorTable
    {
        private readonly bool _dark;
        private HubMenuColors(bool dark) { _dark = dark; UseSystemColors = false; }

        public override Color ToolStripDropDownBackground { get { return _dark ? Color.FromArgb(30, 32, 39) : Color.White; } }
        public override Color MenuItemSelected { get { return _dark ? Color.FromArgb(56, 41, 23) : Color.FromArgb(255, 243, 228); } }
        public override Color MenuItemSelectedGradientBegin { get { return MenuItemSelected; } }
        public override Color MenuItemSelectedGradientEnd { get { return MenuItemSelected; } }
        public override Color MenuBorder { get { return _dark ? Color.FromArgb(68, 74, 91) : Color.FromArgb(210, 216, 224); } }
        public override Color MenuItemBorder { get { return _dark ? Color.FromArgb(252, 150, 31) : Color.FromArgb(224, 118, 12); } }
        public override Color SeparatorDark { get { return MenuBorder; } }
        public override Color SeparatorLight { get { return MenuBorder; } }

        public static ContextMenuStrip CreateMenu(bool dark, Font font)
        {
            return new ContextMenuStrip
            {
                Font = font, ShowImageMargin = false,
                ForeColor = dark ? Color.FromArgb(242, 244, 247) : Color.FromArgb(26, 29, 33),
                Renderer = new ToolStripProfessionalRenderer(new HubMenuColors(dark)) { RoundedEdges = false }
            };
        }

        public static void ReleaseAfterClose(ContextMenuStrip menu, Control owner, Action onClosed)
        {
            // Native popup teardown still uses the handle after the Closed event.
            if (!owner.IsHandleCreated || owner.IsDisposed || owner.Disposing) return;
            try
            {
                owner.BeginInvoke((Action)delegate
                {
                    menu.Dispose();
                    if (onClosed != null) onClosed();
                });
            }
            catch (InvalidOperationException) { }
        }
    }

    internal enum AkIcon
    {
        None, Refresh, Sun, Moon, Search, Pin, Info, Play, Pause, Stop,
        Plus, Minus, Close, Up, Down, Folder, Copy, Trash, Check, Swap,
        Download, Link, Split, Pipette, Bolt, List, Filter, Shield, Lock, Unlock,
        Edit, Save, External, Bold, Italic, Undo, ChevLeft, ChevRight, Star, Google, Person
    }

    internal static class AkDraw
    {
        public static System.Drawing.Drawing2D.GraphicsPath RoundRect(float x, float y, float w, float h, float r)
        {
            System.Drawing.Drawing2D.GraphicsPath p = new System.Drawing.Drawing2D.GraphicsPath();
            float d = System.Math.Min(r * 2f, System.Math.Min(w, h));
            if (d <= 0.5f) { p.AddRectangle(new System.Drawing.RectangleF(x, y, w, h)); return p; }
            p.AddArc(x, y, d, d, 180, 90);
            p.AddArc(x + w - d, y, d, d, 270, 90);
            p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            p.AddArc(x, y + h - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void DrawIcon(System.Drawing.Graphics g, AkIcon icon, float cx, float cy, float sz, System.Drawing.Color color)
        {
            if (icon == AkIcon.None) return;
            System.Drawing.Drawing2D.SmoothingMode oldSm = g.SmoothingMode;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            float r = sz * 0.5f;
            using (System.Drawing.Pen pen = new System.Drawing.Pen(color, 1.5f))
            using (System.Drawing.SolidBrush br = new System.Drawing.SolidBrush(color))
            {
                pen.StartCap = System.Drawing.Drawing2D.LineCap.Round;
                pen.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                pen.LineJoin = System.Drawing.Drawing2D.LineJoin.Round;
                switch (icon)
                {
                    case AkIcon.Refresh:
                        g.DrawArc(pen, cx - r * 0.82f, cy - r * 0.82f, r * 1.64f, r * 1.64f, -55, 295);
                        g.DrawLine(pen, cx + r * 0.28f, cy - r * 0.85f, cx + r * 0.62f, cy - r * 0.52f);
                        g.DrawLine(pen, cx + r * 0.62f, cy - r * 0.52f, cx + r * 0.20f, cy - r * 0.42f);
                        break;
                    case AkIcon.Sun:
                        g.DrawEllipse(pen, cx - r * 0.42f, cy - r * 0.42f, r * 0.84f, r * 0.84f);
                        for (int i = 0; i < 8; i++)
                        {
                            double a = i * System.Math.PI / 4.0;
                            float x1 = cx + (float)(System.Math.Cos(a) * r * 0.68f);
                            float y1 = cy + (float)(System.Math.Sin(a) * r * 0.68f);
                            float x2 = cx + (float)(System.Math.Cos(a) * r * 0.94f);
                            float y2 = cy + (float)(System.Math.Sin(a) * r * 0.94f);
                            g.DrawLine(pen, x1, y1, x2, y2);
                        }
                        break;
                    case AkIcon.Moon:
                        g.DrawArc(pen, cx - r * 0.78f, cy - r * 0.78f, r * 1.56f, r * 1.56f, 40, 235);
                        g.DrawArc(pen, cx - r * 0.30f, cy - r * 0.92f, r * 1.32f, r * 1.32f, 115, 130);
                        break;
                    case AkIcon.Search:
                        g.DrawEllipse(pen, cx - r * 0.82f, cy - r * 0.82f, r * 1.24f, r * 1.24f);
                        g.DrawLine(pen, cx + r * 0.25f, cy + r * 0.25f, cx + r * 0.82f, cy + r * 0.82f);
                        break;
                    case AkIcon.Pin:
                        g.DrawLine(pen, cx - r * 0.48f, cy - r * 0.72f, cx + r * 0.48f, cy - r * 0.72f);
                        g.DrawLine(pen, cx - r * 0.34f, cy - r * 0.72f, cx - r * 0.56f, cy + r * 0.14f);
                        g.DrawLine(pen, cx + r * 0.34f, cy - r * 0.72f, cx + r * 0.56f, cy + r * 0.14f);
                        g.DrawLine(pen, cx - r * 0.66f, cy + r * 0.14f, cx + r * 0.66f, cy + r * 0.14f);
                        g.DrawLine(pen, cx, cy + r * 0.14f, cx, cy + r * 0.86f);
                        break;
                    case AkIcon.Info:
                        g.DrawEllipse(pen, cx - r * 0.85f, cy - r * 0.85f, r * 1.70f, r * 1.70f);
                        g.DrawLine(pen, cx, cy - r * 0.08f, cx, cy + r * 0.48f);
                        g.FillEllipse(br, cx - 1.1f, cy - r * 0.52f, 2.2f, 2.2f);
                        break;
                    case AkIcon.Play:
                        g.FillPolygon(br, new System.Drawing.PointF[] {
                            new System.Drawing.PointF(cx - r * 0.45f, cy - r * 0.68f),
                            new System.Drawing.PointF(cx + r * 0.68f, cy),
                            new System.Drawing.PointF(cx - r * 0.45f, cy + r * 0.68f)
                        });
                        break;
                    case AkIcon.Pause:
                        g.DrawLine(pen, cx - r * 0.36f, cy - r * 0.62f, cx - r * 0.36f, cy + r * 0.62f);
                        g.DrawLine(pen, cx + r * 0.36f, cy - r * 0.62f, cx + r * 0.36f, cy + r * 0.62f);
                        break;
                    case AkIcon.Stop:
                        g.FillRectangle(br, cx - r * 0.56f, cy - r * 0.56f, r * 1.12f, r * 1.12f);
                        break;
                    case AkIcon.Plus:
                        g.DrawLine(pen, cx - r * 0.68f, cy, cx + r * 0.68f, cy);
                        g.DrawLine(pen, cx, cy - r * 0.68f, cx, cy + r * 0.68f);
                        break;
                    case AkIcon.Minus:
                        g.DrawLine(pen, cx - r * 0.68f, cy, cx + r * 0.68f, cy);
                        break;
                    case AkIcon.Close:
                        g.DrawLine(pen, cx - r * 0.58f, cy - r * 0.58f, cx + r * 0.58f, cy + r * 0.58f);
                        g.DrawLine(pen, cx + r * 0.58f, cy - r * 0.58f, cx - r * 0.58f, cy + r * 0.58f);
                        break;
                    case AkIcon.Up:
                        g.DrawLine(pen, cx, cy + r * 0.68f, cx, cy - r * 0.64f);
                        g.DrawLine(pen, cx - r * 0.52f, cy - r * 0.14f, cx, cy - r * 0.66f);
                        g.DrawLine(pen, cx + r * 0.52f, cy - r * 0.14f, cx, cy - r * 0.66f);
                        break;
                    case AkIcon.Down:
                        g.DrawLine(pen, cx, cy - r * 0.68f, cx, cy + r * 0.64f);
                        g.DrawLine(pen, cx - r * 0.52f, cy + r * 0.14f, cx, cy + r * 0.66f);
                        g.DrawLine(pen, cx + r * 0.52f, cy + r * 0.14f, cx, cy + r * 0.66f);
                        break;
                    case AkIcon.Folder:
                        g.DrawPolygon(pen, new System.Drawing.PointF[] {
                            new System.Drawing.PointF(cx - r * 0.85f, cy - r * 0.56f),
                            new System.Drawing.PointF(cx - r * 0.22f, cy - r * 0.56f),
                            new System.Drawing.PointF(cx - r * 0.04f, cy - r * 0.34f),
                            new System.Drawing.PointF(cx + r * 0.85f, cy - r * 0.34f),
                            new System.Drawing.PointF(cx + r * 0.85f, cy + r * 0.64f),
                            new System.Drawing.PointF(cx - r * 0.85f, cy + r * 0.64f)
                        });
                        break;
                    case AkIcon.Copy:
                        g.DrawRectangle(pen, cx - r * 0.26f, cy - r * 0.26f, r * 1.02f, r * 1.02f);
                        g.DrawLine(pen, cx - r * 0.68f, cy + r * 0.30f, cx - r * 0.68f, cy - r * 0.68f);
                        g.DrawLine(pen, cx - r * 0.68f, cy - r * 0.68f, cx + r * 0.30f, cy - r * 0.68f);
                        break;
                    case AkIcon.Trash:
                        g.DrawLine(pen, cx - r * 0.76f, cy - r * 0.44f, cx + r * 0.76f, cy - r * 0.44f);
                        g.DrawLine(pen, cx - r * 0.28f, cy - r * 0.74f, cx + r * 0.28f, cy - r * 0.74f);
                        g.DrawRectangle(pen, cx - r * 0.54f, cy - r * 0.42f, r * 1.08f, r * 1.16f);
                        break;
                    case AkIcon.Check:
                        g.DrawLine(pen, cx - r * 0.68f, cy + r * 0.04f, cx - r * 0.14f, cy + r * 0.58f);
                        g.DrawLine(pen, cx - r * 0.14f, cy + r * 0.58f, cx + r * 0.74f, cy - r * 0.52f);
                        break;
                    case AkIcon.Swap:
                        g.DrawLine(pen, cx - r * 0.70f, cy - r * 0.32f, cx + r * 0.70f, cy - r * 0.32f);
                        g.DrawLine(pen, cx + r * 0.32f, cy - r * 0.68f, cx + r * 0.72f, cy - r * 0.32f);
                        g.DrawLine(pen, cx + r * 0.70f, cy + r * 0.34f, cx - r * 0.70f, cy + r * 0.34f);
                        g.DrawLine(pen, cx - r * 0.32f, cy + r * 0.70f, cx - r * 0.72f, cy + r * 0.34f);
                        break;
                    case AkIcon.Download:
                        g.DrawLine(pen, cx, cy - r * 0.72f, cx, cy + r * 0.28f);
                        g.DrawLine(pen, cx - r * 0.44f, cy - r * 0.12f, cx, cy + r * 0.32f);
                        g.DrawLine(pen, cx + r * 0.44f, cy - r * 0.12f, cx, cy + r * 0.32f);
                        g.DrawLine(pen, cx - r * 0.74f, cy + r * 0.72f, cx + r * 0.74f, cy + r * 0.72f);
                        break;
                    case AkIcon.Link:
                    case AkIcon.External:
                        g.DrawLine(pen, cx - r * 0.58f, cy + r * 0.58f, cx + r * 0.62f, cy - r * 0.62f);
                        g.DrawLine(pen, cx - r * 0.06f, cy - r * 0.64f, cx + r * 0.64f, cy - r * 0.64f);
                        g.DrawLine(pen, cx + r * 0.64f, cy - r * 0.64f, cx + r * 0.64f, cy + r * 0.06f);
                        break;
                    case AkIcon.Split:
                        g.DrawRectangle(pen, cx - r * 0.82f, cy - r * 0.64f, r * 1.64f, r * 1.28f);
                        g.DrawLine(pen, cx, cy - r * 0.64f, cx, cy + r * 0.64f);
                        break;
                    case AkIcon.Pipette:
                        g.DrawLine(pen, cx - r * 0.66f, cy + r * 0.66f, cx + r * 0.40f, cy - r * 0.40f);
                        g.DrawLine(pen, cx + r * 0.12f, cy - r * 0.68f, cx + r * 0.68f, cy - r * 0.12f);
                        break;
                    case AkIcon.Bolt:
                        g.DrawPolygon(pen, new System.Drawing.PointF[] {
                            new System.Drawing.PointF(cx + r * 0.14f, cy - r * 0.82f),
                            new System.Drawing.PointF(cx - r * 0.62f, cy + r * 0.08f),
                            new System.Drawing.PointF(cx - r * 0.04f, cy + r * 0.08f),
                            new System.Drawing.PointF(cx - r * 0.18f, cy + r * 0.82f),
                            new System.Drawing.PointF(cx + r * 0.62f, cy - r * 0.10f),
                            new System.Drawing.PointF(cx + r * 0.04f, cy - r * 0.10f)
                        });
                        break;
                    case AkIcon.List:
                        g.DrawLine(pen, cx - r * 0.72f, cy - r * 0.46f, cx + r * 0.72f, cy - r * 0.46f);
                        g.DrawLine(pen, cx - r * 0.72f, cy, cx + r * 0.72f, cy);
                        g.DrawLine(pen, cx - r * 0.72f, cy + r * 0.46f, cx + r * 0.72f, cy + r * 0.46f);
                        break;
                    case AkIcon.Filter:
                        g.DrawPolygon(pen, new System.Drawing.PointF[] {
                            new System.Drawing.PointF(cx - r * 0.78f, cy - r * 0.60f),
                            new System.Drawing.PointF(cx + r * 0.78f, cy - r * 0.60f),
                            new System.Drawing.PointF(cx + r * 0.16f, cy + r * 0.08f),
                            new System.Drawing.PointF(cx + r * 0.16f, cy + r * 0.68f),
                            new System.Drawing.PointF(cx - r * 0.16f, cy + r * 0.52f),
                            new System.Drawing.PointF(cx - r * 0.16f, cy + r * 0.08f)
                        });
                        break;
                    case AkIcon.Shield:
                        g.DrawPolygon(pen, new System.Drawing.PointF[] {
                            new System.Drawing.PointF(cx, cy - r * 0.82f),
                            new System.Drawing.PointF(cx + r * 0.72f, cy - r * 0.44f),
                            new System.Drawing.PointF(cx + r * 0.58f, cy + r * 0.34f),
                            new System.Drawing.PointF(cx, cy + r * 0.82f),
                            new System.Drawing.PointF(cx - r * 0.58f, cy + r * 0.34f),
                            new System.Drawing.PointF(cx - r * 0.72f, cy - r * 0.44f)
                        });
                        break;
                    case AkIcon.Person:
                        g.DrawEllipse(pen,cx-r*.36f,cy-r*.87f,r*.72f,r*.72f);
                        g.DrawArc(pen,cx-r*.8f,cy+r*.12f,r*1.6f,r*1.4f,180,180);
                        break;
                    case AkIcon.Lock:
                        g.DrawRectangle(pen, cx - r * 0.58f, cy - r * 0.08f, r * 1.16f, r * 0.84f);
                        g.DrawArc(pen, cx - r * 0.38f, cy - r * 0.76f, r * 0.76f, r * 0.84f, 180, 180);
                        break;
                    case AkIcon.Unlock:
                        g.DrawRectangle(pen, cx - r * 0.58f, cy - r * 0.08f, r * 1.16f, r * 0.84f);
                        g.DrawArc(pen, cx - r * 0.38f, cy - r * 0.76f, r * 0.76f, r * 0.84f, 180, 130);
                        break;
                    case AkIcon.Save:
                        g.DrawRectangle(pen, cx - r * 0.72f, cy - r * 0.72f, r * 1.44f, r * 1.44f);
                        g.DrawRectangle(pen, cx - r * 0.42f, cy - r * 0.72f, r * 0.72f, r * 0.48f);
                        g.DrawRectangle(pen, cx - r * 0.44f, cy + r * 0.14f, r * 0.88f, r * 0.58f);
                        break;
                    case AkIcon.Edit:
                        g.DrawLine(pen, cx - r * 0.62f, cy + r * 0.62f, cx + r * 0.56f, cy - r * 0.56f);
                        g.DrawLine(pen, cx + r * 0.24f, cy - r * 0.74f, cx + r * 0.74f, cy - r * 0.24f);
                        g.DrawLine(pen, cx - r * 0.72f, cy + r * 0.72f, cx - r * 0.34f, cy + r * 0.62f);
                        break;
                    case AkIcon.Undo:
                        g.DrawArc(pen, cx - r * 0.52f, cy - r * 0.34f, r * 1.24f, r * 1.04f, -135, 225);
                        g.DrawLine(pen, cx - r * 0.72f, cy - r * 0.22f, cx - r * 0.28f, cy - r * 0.62f);
                        g.DrawLine(pen, cx - r * 0.72f, cy - r * 0.22f, cx - r * 0.24f, cy + r * 0.10f);
                        break;
                    case AkIcon.ChevLeft:
                        g.DrawLine(pen, cx + r * 0.28f, cy - r * 0.58f, cx - r * 0.34f, cy);
                        g.DrawLine(pen, cx - r * 0.34f, cy, cx + r * 0.28f, cy + r * 0.58f);
                        break;
                    case AkIcon.ChevRight:
                        g.DrawLine(pen, cx - r * 0.28f, cy - r * 0.58f, cx + r * 0.34f, cy);
                        g.DrawLine(pen, cx + r * 0.34f, cy, cx - r * 0.28f, cy + r * 0.58f);
                        break;
                    case AkIcon.Star:
                        System.Drawing.PointF[] sp = new System.Drawing.PointF[10];
                        for (int k = 0; k < 10; k++)
                        {
                            double ang = -System.Math.PI / 2.0 + k * System.Math.PI / 5.0;
                            float rad = (k % 2 == 0) ? r * 0.85f : r * 0.38f;
                            sp[k] = new System.Drawing.PointF(cx + (float)(System.Math.Cos(ang) * rad), cy + (float)(System.Math.Sin(ang) * rad));
                        }
                        g.DrawPolygon(pen, sp);
                        break;
                }
            }
            g.SmoothingMode = oldSm;
        }
    }

    internal sealed class AkButton : System.Windows.Forms.Button
    {
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<System.Windows.Forms.Form, ButtonHint> Hints =
            new System.Runtime.CompilerServices.ConditionalWeakTable<System.Windows.Forms.Form, ButtonHint>();
        public AkKind Kind = AkKind.Secondary;
        public AkIcon Icon = AkIcon.None;
        public bool Active = false;
        public bool Dark = true;
        public int Radius = 6;
        public float VisualScale = 1f;

        // Official Google G, loaded only when the sign-in option is available.
        // https://www.gstatic.com/images/branding/product/2x/googleg_48dp.png
        private static readonly Lazy<Bitmap> googleMark = new Lazy<Bitmap>(delegate {
            using(var stream=new MemoryStream(Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAGAAAABgCAYAAADimHc4AAAJH0lEQVR42u1cDWxT1xW+kJgkK2vROnUtbFQabdciaMDvPSewguPnpEWKYH12wjYYgrYDbWvXDW0T0sbmjdgJaVqQtv5Fpe1oGttJ2KDlpyRxxFR1aLQw2qpbKVsXjbLWfyTgnxQn4LtzSCdnGzTP9rX9nrmf9ClWiN/P99177jnnXkE4ODg4ODi0BtrYWBKWTXODsviNgFV0BizCi35Z+oPfIpwMWsSA3ypEgGN+i3QxaJHO+63iEPx8P2CVjgRlaRd859GgVbw/LAumk8tuKSMckyMoG40BWdoEoh8EMWNBq0RZMGCREuPGiC0hq1CD5hKOccAoXQgitQWtwiCKlSeGYIY8E5RNS8jViEGzuRxG+joclShIIem3SicCsvBQwDx3Oil2nKquroAw8EOI5R/iy2uKFiEMPzcXpRGUkCkw3R+AMPMRvqymiQu8LH2HOshUUgzALMQvC2/gy+mJkFUdDVmqBKJXYOoHC2wrpI0X8IX0SExzA7K4hZrNpURPwPwdws07DETQyvpw+EPLwpuJHoCFE4scXouLdEg2WTS+0Iot2hKOfUjC6ppoDRgjQfyd+JDFTmx9+OWqOzXUs5k7LWAR914V4lulZLBWWq+tkW8Vd3PxCxTzIUXr5OIXCCB+Exe/QAhZpdVc/AIhXFt1R+HyfMEPLYJX4fML0EndDnRhpRqUpUegvbwD1qNe6P3/s2jFxzYyiP92/lI+4RyI7IEZt2qoVphNVOK0VboecvavwXefxuZaUYiPwG2+fAgPo/h1SG3XYPuaRabml033wjUP6Vr8UK0k5ryxJgvHA7XSPSRHgNm7FDuzuhMf91BRnByKH4XZ9b189ODxHlC1/wDWkxFdiI/A/keuxMdtyYDFOIfkGR/VifPwhIXmxcc4DAva6RwZ8Fwhj4wMmytn4FEXzYqPGHn+up+E7fPj7Ee+6NRKRU+0CnqIlCd8hsDoK2X07MO3MlxsRQfhmBwg/rfHfAb6H8ZaZ9Lg3WKW4ktPEA51GPOVHEfhJ/LjnTNoWFmQkfgYb/mpNPWj34iCX46JvRV06IHb0x35QdjI+ALhUIexfsN2FPuK7J9GI5tn02CtWgNMjYRDHSglU0b7Sk+j0JNx5MnraajeOFl5f4BwqAeIL6K4apnouYaeWTXvSg21C3hMhXCkYUB/6WYUNh1eSlU3zrlcpesmHOkh0W8YQFEzYfzRG2loQqoaqJMWEI60iq9SyIBiKGamPN9xHQ3bK2mwfsEg4Ug7/bwTRcyWo/sqaPyXs5oIR3q4MGBYgwKyYLKvYibJMWRXjGqdFldUfd8LhGtmY0DJ2wTADbjEXeozIF+pl9EMeJIb8AmdkTfVz4A+wx9ZGJDoM6znBnzCpthQOg2491kYALXEXdyAFM0OWq62BhhiYQDtL5/NDUixtjU+U20ammBiwMvkM9yAiYyoa8dA7E6yMAAbetyAFM3OuMgNKCCtzSOLeAgq7AyozusinBwov5kbMIHOmFFlHVDydxYGQEG3hBugehFmX4iN9hs2cAPUp6HsWxH9hqe4ASlWP5asULsZ72JiQF/JO9yAcdY0xc6qb0f7DN9i1o72VcziBmA7Oqa6M4x1wHwW4g/3VZx3/E56mBsAdEZfImpBu0lJtluSb75yA63vrqeix3aU5BjQ5CrNFWEjZSOjDZmt6W5L+jIVv2vfbXSRV6Gi136JRq9iJDqFxRnrYWJAc2wNSQOYCf0sXeGjvnK6eXcViv5fFDxKF9EhhHZqAPGGmaSgWyJ3ZHQuVC0He2fQlT13o+CXoXLR2NUwn+gMsjO+nFkGROmU9I8m+kpPqRHft/9L1Ny1AsX+NPbpz4DIfiYGuKIvk0wA4j72qVuOvml0+0uVKK4qGj22VbqJ/S2xSrkpkmRigDOaWSaY6DUsuJL4gb7pdP0uMwqr3gC3cmahe8VMnYz+XmY1QNPZOdkcUT/6v+IfPXgjXdZdj6KmT7f9NaF9g4FoGJAyrmRYAb9FskFiwHDfRPE79t5Oq7w2FDNzemzPEI2iduvI7BpX7AzDIuynJBskD5CyWG/Z8Ln+Crpp9yIUkAkFr81FNIa6tuQ1Na7IMVbiw7UumrfGv0iyxZ69X26z99yTEpCZCfZHiEaAR0ZScZ8Vo/vYPNzza8uNXvspFI01BbftRbx+YcUfngHNskPMO6CuqJWwguSxrWNuQGphPiZ57r2tIOK7ovNgoXyPvfiRY4QpHI6pKFQOTYgLbvtG86H8/BfBeB+p876fL912JJGb7md8OWENEGmh0W0fSwmXi5Ck/EV0KytIjo604HUlt6LAvf46npGtpHc93sN48yV6mOQKosfeig+eeypvQbq6YfGeFZ8lDFDd1fA5GEAPosGXu1/1jhYqt4SzFh+rZ2tzXCK5wi0HlpVBS+F4fkxAKjHIln4vdtnvr+q03UpUYm534zTJbRcxrMGgOQjXGZ3sXqaOB2lN23vZZj7tJNfABRPCRBQfOv+0DYGYfzK6bR6oJR7HGSl47M3w+22QUT1n9NoOwN+9mxI8PUqeVXTJr32ZLrynlznC15J8AMLD12FKJ/Ghi5GL258CUc+lVXRZmqIyySPQhF8UqwHIqt9uopbWD9SGni2kEBDdtp3FbILUuY4u3fb6pP1+h4NOJYVAY3djCcTf7uI1AdlIv/qEF0f5/7eanZE/L24NpZupsS9qMFMpZhOQ1c+6qKUlNPGsz8k6R/QGwgCMZoJ9R7GbYOr4LjW3vYsGnIBqdxbRGmAm/KrYTZA6155Y4gzeRLQKWBPs0LKIFKkB+6DIm060DrGr4SvYTige4ZWLMLC2YFOS6AXYDsCdL9iMv6Bn8WEv5AOosC1Er8CeDBRtR/QmPFb6sKa1mzpWX0v0DmwDG7vsa+HF/qUH8QWP7TCEHYkUG3D7EV7uIZzWGh31xyDWLydFjFS72NuwGs8JFVr08TXKtkfy2K3kagQe3L3UUnYrf8tvfFfegMX1R7BZM4twjMPkVSqhx/9j4H7WtQQsqIMQ+l7AzR1jh3IT4Zj8IABu/ghupQFzcBQPhByAkHECPvuNXuUc7lFjjg6fP8bNGvi3f+DIxpACf/sb+Px9+H6d0PnNzxMODg4ODg6N4d82uz3F/TzOlwAAAABJRU5ErkJggg==")))
            using(var original=new Bitmap(stream)) return new Bitmap(original);
        });
        public string Hint;
        private bool _hov = false;
        private bool _down = false;

        public AkButton()
        {
            SetStyle(System.Windows.Forms.ControlStyles.AllPaintingInWmPaint |
                     System.Windows.Forms.ControlStyles.OptimizedDoubleBuffer |
                     System.Windows.Forms.ControlStyles.UserPaint |
                     System.Windows.Forms.ControlStyles.ResizeRedraw, true);
            FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = System.Windows.Forms.Cursors.Hand;
            UseMnemonic = false;
        }

        public static void SetHint(System.Windows.Forms.ToolTip fallback, System.Windows.Forms.Control control, string text)
        {
            AkButton button = control as AkButton;
            if (button != null) button.Hint = text;
            else fallback.SetToolTip(control, text);
        }

        private string IconLabel()
        {
            switch (Icon)
            {
                case AkIcon.Refresh: return "Ανανέωση";
                case AkIcon.Sun:
                case AkIcon.Moon: return "Εναλλαγή θέματος";
                case AkIcon.Pin: return "Πάντα στην κορυφή";
                case AkIcon.Search: return "Αναζήτηση";
                case AkIcon.Info: return "Πληροφορίες";
                case AkIcon.Play: return "Έναρξη";
                case AkIcon.Pause: return "Παύση";
                case AkIcon.Stop: return "Διακοπή";
                case AkIcon.Plus: return "Προσθήκη";
                case AkIcon.Minus: return "Αφαίρεση";
                case AkIcon.Close: return "Κλείσιμο";
                case AkIcon.Folder: return "Άνοιγμα φακέλου";
                case AkIcon.Copy: return "Αντιγραφή";
                case AkIcon.Trash: return "Διαγραφή";
                case AkIcon.Swap: return "Εναλλαγή";
                case AkIcon.Download: return "Λήψη";
                case AkIcon.Pipette: return "Επιλογή χρώματος";
                case AkIcon.Filter: return "Φίλτρα";
                case AkIcon.Edit: return "Επεξεργασία";
                case AkIcon.Save: return "Αποθήκευση";
                case AkIcon.External: return "Άνοιγμα σε νέο παράθυρο";
                case AkIcon.ChevLeft: return "Προηγούμενο";
                case AkIcon.ChevRight: return "Επόμενο";
                case AkIcon.None: return "";
                default: return Icon.ToString();
            }
        }

        protected override void OnHandleCreated(System.EventArgs e)
        {
            base.OnHandleCreated(e);
            if (System.String.IsNullOrEmpty(Text) && System.String.IsNullOrEmpty(AccessibleName))
                AccessibleName = System.String.IsNullOrEmpty(Hint) ? IconLabel() : Hint;
        }

        internal string HintText()
        {
            if (!System.String.IsNullOrEmpty(Hint)) return Hint;
            if (System.String.IsNullOrEmpty(Text))
                return System.String.IsNullOrEmpty(AccessibleName) ? IconLabel() : AccessibleName;
            int space = Width - (int)System.Math.Round((Icon == AkIcon.None ? 12 : 31) * VisualScale);
            int natural = System.Windows.Forms.TextRenderer.MeasureText(Text, Font, System.Drawing.Size.Empty,
                System.Windows.Forms.TextFormatFlags.NoPadding | System.Windows.Forms.TextFormatFlags.NoPrefix |
                System.Windows.Forms.TextFormatFlags.SingleLine).Width;
            return natural > space ? Text : "";
        }

        private void ShowHint()
        {
            if (!Enabled || !Visible) return;
            System.Windows.Forms.Form form = FindForm();
            string text = HintText();
            if (form == null || System.String.IsNullOrEmpty(text)) return;
            Hints.GetValue(form, delegate(System.Windows.Forms.Form owner) { return new ButtonHint(owner); }).Show(this, text);
        }

        private bool HideHint()
        {
            System.Windows.Forms.Form form = FindForm();
            ButtonHint hint;
            return form != null && Hints.TryGetValue(form, out hint) && hint.Hide(this);
        }

        private sealed class ButtonHint
        {
            private readonly System.Windows.Forms.ToolTip _tip = new System.Windows.Forms.ToolTip();
            private AkButton _anchor;
            private int _shownAt;

            public ButtonHint(System.Windows.Forms.Form owner)
            {
                _tip.OwnerDraw = true;
                _tip.Draw += delegate(object sender, System.Windows.Forms.DrawToolTipEventArgs e)
                { e.DrawBackground(); e.DrawBorder(); e.DrawText(System.Windows.Forms.TextFormatFlags.NoPrefix | System.Windows.Forms.TextFormatFlags.VerticalCenter | System.Windows.Forms.TextFormatFlags.HorizontalCenter); };
                owner.Disposed += delegate { _tip.Dispose(); _anchor = null; };
                owner.Deactivate += delegate { if (_anchor != null) Hide(_anchor); };
            }

            public void Show(AkButton anchor, string text)
            {
                if (_anchor != null) Hide(_anchor);
                _tip.BackColor = anchor.Dark ? System.Drawing.Color.FromArgb(30, 32, 39) : System.Drawing.Color.White;
                _tip.ForeColor = anchor.Dark ? System.Drawing.Color.FromArgb(242, 244, 247) : System.Drawing.Color.FromArgb(26, 29, 33);
                _anchor = anchor;
                _shownAt = System.Environment.TickCount;
                _tip.Show(text, anchor, anchor.Width / 2, anchor.Height + 4, 5000);
            }

            public bool Hide(AkButton anchor)
            {
                if (_anchor != anchor) return false;
                _anchor = null;
                if (!anchor.IsDisposed && anchor.IsHandleCreated) _tip.Hide(anchor);
                return unchecked((uint)(System.Environment.TickCount - _shownAt)) < 5000;
            }
        }

        protected override void OnMouseEnter(System.EventArgs e) { _hov = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseHover(System.EventArgs e) { base.OnMouseHover(e); ShowHint(); }
        protected override void OnMouseLeave(System.EventArgs e) { _hov = false; _down = false; HideHint(); Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(System.Windows.Forms.MouseEventArgs e) { HideHint(); if (Enabled && e.Button == System.Windows.Forms.MouseButtons.Left) { _down = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(System.Windows.Forms.MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnGotFocus(System.EventArgs e) { base.OnGotFocus(e); if (ShowFocusCues && System.Windows.Forms.Control.MouseButtons == System.Windows.Forms.MouseButtons.None) ShowHint(); Invalidate(); }
        protected override void OnLostFocus(System.EventArgs e) { _down = false; HideHint(); base.OnLostFocus(e); Invalidate(); }
        protected override void OnEnabledChanged(System.EventArgs e)
        {
            if (!Enabled) { _down = false; HideHint(); }
            Cursor = Enabled ? System.Windows.Forms.Cursors.Hand : System.Windows.Forms.Cursors.Default;
            base.OnEnabledChanged(e);
            Invalidate();
        }
        protected override void OnKeyDown(System.Windows.Forms.KeyEventArgs e) { if (e.KeyCode == System.Windows.Forms.Keys.Space) { _down = true; Invalidate(); } base.OnKeyDown(e); }
        protected override void OnKeyUp(System.Windows.Forms.KeyEventArgs e) { if (e.KeyCode == System.Windows.Forms.Keys.Space) { _down = false; Invalidate(); } base.OnKeyUp(e); }
        protected override bool ProcessCmdKey(ref System.Windows.Forms.Message msg, System.Windows.Forms.Keys keyData)
        {
            if (keyData == System.Windows.Forms.Keys.Escape && HideHint()) return true;
            if (keyData == System.Windows.Forms.Keys.Enter) { HideHint(); PerformClick(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnPaint(System.Windows.Forms.PaintEventArgs e)
        {
            System.Drawing.Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            System.Drawing.Color parentBg = Parent != null ? Parent.BackColor : (Dark ? System.Drawing.Color.FromArgb(20, 21, 25) : System.Drawing.Color.FromArgb(248, 249, 250));
            g.Clear(parentBg);

            System.Drawing.Color accent = Dark ? System.Drawing.Color.FromArgb(252, 150, 31) : System.Drawing.Color.FromArgb(224, 118, 12);
            System.Drawing.Color accentHov = Dark ? System.Drawing.Color.FromArgb(255, 169, 64) : System.Drawing.Color.FromArgb(204, 102, 8);
            System.Drawing.Color surf = Dark ? System.Drawing.Color.FromArgb(37, 40, 49) : System.Drawing.Color.White;
            System.Drawing.Color surfHov = Dark ? System.Drawing.Color.FromArgb(48, 52, 65) : System.Drawing.Color.FromArgb(236, 239, 243);
            System.Drawing.Color border = Dark ? System.Drawing.Color.FromArgb(68, 74, 91) : System.Drawing.Color.FromArgb(210, 216, 224);
            System.Drawing.Color borderHov = Dark ? System.Drawing.Color.FromArgb(84, 89, 95) : System.Drawing.Color.FromArgb(176, 184, 196);
            System.Drawing.Color fgMain = Dark ? System.Drawing.Color.FromArgb(242, 244, 247) : System.Drawing.Color.FromArgb(26, 29, 33);
            System.Drawing.Color fgMuted = Dark ? System.Drawing.Color.FromArgb(160, 171, 192) : System.Drawing.Color.FromArgb(95, 104, 116);
            System.Drawing.Color fgDis = Dark ? System.Drawing.Color.FromArgb(92, 97, 104) : System.Drawing.Color.FromArgb(170, 178, 188);

            bool en = Enabled;
            if (Kind == AkKind.Avatar)
            {
                System.Drawing.Color avAccent = Dark ? System.Drawing.Color.FromArgb(252, 150, 31) : System.Drawing.Color.FromArgb(165, 76, 0);
                System.Drawing.Color avRing = !en ? fgDis : (Active ? avAccent : (_hov ? fgMain : borderHov));
                System.Drawing.Color avGlyph = !en ? fgDis : (Active ? avAccent : fgMain);
                System.Drawing.Color avFill = !en ? parentBg : (_down ? (Dark ? System.Drawing.Color.FromArgb(28, 30, 36) : System.Drawing.Color.FromArgb(224, 229, 236)) : (_hov ? surfHov : surf));
                float d = System.Math.Min(Height - 4f, 30f * VisualScale);
                float cx = 3f * VisualScale + d * 0.5f;
                float cy = Height * 0.5f + ((_down && en) ? 0.8f : 0f);
                using (System.Drawing.SolidBrush br = new System.Drawing.SolidBrush(avFill))
                    g.FillEllipse(br, cx - d * 0.5f, cy - d * 0.5f, d, d);
                using (System.Drawing.Pen rp = new System.Drawing.Pen(avRing, System.Math.Max(1.1f, 1.15f * VisualScale)))
                    g.DrawEllipse(rp, cx - d * 0.5f, cy - d * 0.5f, d, d);
                AkDraw.DrawIcon(g, AkIcon.Person, cx, cy, 16.5f * VisualScale, avGlyph);
                float chX = cx + d * 0.5f + 7f * VisualScale;
                float chS = 3.2f * VisualScale;
                using (System.Drawing.Pen cp = new System.Drawing.Pen(avGlyph, System.Math.Max(1.25f, 1.4f * VisualScale)))
                {
                    cp.StartCap = System.Drawing.Drawing2D.LineCap.Round;
                    cp.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                    cp.LineJoin = System.Drawing.Drawing2D.LineJoin.Round;
                    g.DrawLines(cp, new System.Drawing.PointF[] {
                        new System.Drawing.PointF(chX - chS, cy - chS * 0.45f),
                        new System.Drawing.PointF(chX, cy + chS * 0.55f),
                        new System.Drawing.PointF(chX + chS, cy - chS * 0.45f)
                    });
                }
                if (Focused && ShowFocusCues && Width > 8 && Height > 8)
                {
                    using (System.Drawing.Drawing2D.GraphicsPath gp = AkDraw.RoundRect(1.5f, 1.5f, Width - 4f, Height - 4f, Height * 0.45f))
                    using (System.Drawing.Pen fp = new System.Drawing.Pen(accent, 1.8f))
                        g.DrawPath(fp, gp);
                }
                return;
            }
            System.Drawing.Color bg = parentBg;
            System.Drawing.Color bd = System.Drawing.Color.Transparent;
            System.Drawing.Color fg = en ? fgMain : fgDis;
            bool drawFill = false;

            if (Kind == AkKind.Primary)
            {
                drawFill = true;
                bg = en ? (_hov ? accentHov : accent) : (Dark ? System.Drawing.Color.FromArgb(56, 48, 38) : System.Drawing.Color.FromArgb(228, 224, 218));
                fg = en ? (Dark ? System.Drawing.Color.FromArgb(20, 21, 23) : System.Drawing.Color.White) : fgDis;
            }
            else if (Kind == AkKind.AccentOutline)
            {
                drawFill = true;
                bg = en ? (_hov ? (Dark ? System.Drawing.Color.FromArgb(56, 41, 23) : System.Drawing.Color.FromArgb(255, 243, 228)) : surf) : (Dark ? System.Drawing.Color.FromArgb(32, 34, 36) : System.Drawing.Color.FromArgb(244, 246, 248));
                bd = en ? accent : border;
                fg = en ? accent : fgDis;
            }
            else if (Kind == AkKind.Danger)
            {
                drawFill = true;
                System.Drawing.Color red = Dark ? System.Drawing.Color.FromArgb(240, 104, 118) : System.Drawing.Color.FromArgb(196, 40, 56);
                bg = en ? (_hov ? (Dark ? System.Drawing.Color.FromArgb(62, 30, 36) : System.Drawing.Color.FromArgb(254, 228, 231)) : (Dark ? System.Drawing.Color.FromArgb(46, 28, 32) : System.Drawing.Color.FromArgb(255, 240, 242))) : surf;
                bd = en ? (Dark ? System.Drawing.Color.FromArgb(116, 48, 58) : System.Drawing.Color.FromArgb(236, 154, 164)) : border;
                fg = en ? red : fgDis;
            }
            else if (Kind == AkKind.Tab)
            {
                drawFill = (Active || _hov) && en;
                bg = surfHov;
                if(Active){bg=Dark ? Color.FromArgb(56,41,23) : Color.FromArgb(255,243,228); bd=accent;}
                fg = en ? (Active ? accent : (_hov ? fgMain : fgMuted)) : fgDis;
            }
            else if (Kind == AkKind.Ghost)
            {
                drawFill = (Active || _hov) && en;
                bg = Active ? (Dark ? System.Drawing.Color.FromArgb(56, 41, 23) : System.Drawing.Color.FromArgb(255, 243, 228)) : surfHov;
                bd = Active ? accent : System.Drawing.Color.Transparent;
                fg = en ? (Active ? accent : (_hov ? fgMain : fgMuted)) : fgDis;
            }
            else // Secondary (Ariakit tactile elevated pill)
            {
                drawFill = true;
                bg = en ? (Active ? (Dark ? System.Drawing.Color.FromArgb(56, 41, 23) : System.Drawing.Color.FromArgb(255, 243, 228)) : (_hov ? surfHov : surf)) : (Dark ? System.Drawing.Color.FromArgb(32, 34, 36) : System.Drawing.Color.FromArgb(245, 247, 249));
                bd = en ? (Active ? accent : (_hov ? borderHov : border)) : (Dark ? System.Drawing.Color.FromArgb(44, 47, 50) : System.Drawing.Color.FromArgb(224, 228, 234));
                fg = en ? (Active ? accent : fgMain) : fgDis;
            }

            if (_down && en)
                bg = Kind == AkKind.Primary ? System.Drawing.Color.FromArgb(229, 132, 20) :
                    (Dark ? System.Drawing.Color.FromArgb(32, 34, 37) : System.Drawing.Color.FromArgb(219, 224, 232));
            if (Icon==AkIcon.Google && en) {
                bg=_down?Color.FromArgb(220,227,239):_hov?Color.FromArgb(241,245,251):Color.White;
                fg=Color.FromArgb(31,31,31);
                bd=Color.FromArgb(116,119,117);
            }
            float ox = 0.5f, oy = (_down && en) ? 1.5f : 0.5f;
            float rw = Width - 1.5f, rh = Height - 1.5f - ((_down && en) ? 1f : 0f);
            if (drawFill || bd.A > 0)
            {
                using (System.Drawing.Drawing2D.GraphicsPath gp = AkDraw.RoundRect(ox, oy, rw, rh, Radius))
                {
                    if (drawFill) using (System.Drawing.SolidBrush br = new System.Drawing.SolidBrush(bg)) g.FillPath(br, gp);
                    if (bd.A > 0) using (System.Drawing.Pen p = new System.Drawing.Pen(bd, 1f)) g.DrawPath(p, gp);
                }
            }
            
            if (Focused && ShowFocusCues && Width > 8 && Height > 8)
            {
                using (System.Drawing.Drawing2D.GraphicsPath gp = AkDraw.RoundRect(2, 2, Width - 5, Height - 5, Radius))
                using (System.Drawing.Pen p = new System.Drawing.Pen(Kind == AkKind.Primary ? fg : accent, 2f))
                    g.DrawPath(p, gp);
            }

            string txt = Text ?? "";
            int inset = (int)System.Math.Round(6 * VisualScale);
            System.Windows.Forms.TextFormatFlags flags = System.Windows.Forms.TextFormatFlags.SingleLine |
                System.Windows.Forms.TextFormatFlags.VerticalCenter | System.Windows.Forms.TextFormatFlags.NoPrefix |
                System.Windows.Forms.TextFormatFlags.NoPadding | System.Windows.Forms.TextFormatFlags.EndEllipsis;
            float yShift = (_down && en) ? 1f : 0f;
            if (Icon != AkIcon.None && txt.Length == 0)
            {
                AkDraw.DrawIcon(g, Icon, Width * 0.5f, Height * 0.5f + yShift, 13.5f * VisualScale, fg);
            }
            else if (Icon != AkIcon.None)
            {
                System.Drawing.Size ts = System.Windows.Forms.TextRenderer.MeasureText(g, txt, Font, new System.Drawing.Size(int.MaxValue, int.MaxValue), flags);
                int iconW = (int)System.Math.Round((Icon==AkIcon.Google ? 21 : 13) * VisualScale);
                int startX = System.Math.Max(inset, (Width - iconW - inset - ts.Width) / 2);
                if(Icon==AkIcon.Google)
                {
                    var saved=g.Save();
                    g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    g.DrawImage(googleMark.Value,startX,(Height-iconW)/2+(int)yShift,iconW,iconW);
                    g.Restore(saved);
                }
                else AkDraw.DrawIcon(g, Icon, startX + iconW * 0.5f, Height * 0.5f + yShift, 12.5f * VisualScale, fg);
                int textLeft = startX + iconW + inset;
                if (textLeft < Width - inset)
                    System.Windows.Forms.TextRenderer.DrawText(g, txt, Font, new System.Drawing.Rectangle(textLeft, (int)yShift, Width - textLeft - inset, Height), fg, flags);
            }
            else
            {
                System.Drawing.Rectangle tr = new System.Drawing.Rectangle(inset, (int)yShift, System.Math.Max(1, Width - inset * 2), Height);
                System.Windows.Forms.TextRenderer.DrawText(g, txt, Font, tr, fg, flags | System.Windows.Forms.TextFormatFlags.HorizontalCenter);
            }
        }
    }

}
