using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace NillyMediaLite
{
    internal static class MediaDesignProbe
    {
        [StructLayout(LayoutKind.Sequential)] private struct CursorPosition { public int X, Y; }
        [DllImport("user32.dll")] private static extern bool GetCursorPos(out CursorPosition point);
        [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);

        [STAThread]
        private static int Main(string[] args)
        {
            new Application();
            CursorPosition old;
            GetCursorPos(out old);
            MainWindow window = new MainWindow(null);
            try
            {
                window.Topmost = true; // Keep the pointer test above any installed player's pin-to-top window.
                window.Show();
                window.Activate();
                Pump(50);
                int cases = 0;
                foreach (double width in new[] { 620.0, 740.0, 880.0 })
                {
                    window.Width = width;
                    window.Height = 420;
                    foreach (int mode in new[] { 0, 1 })
                    {
                        window.SwitchMode(mode);
                        Pump(25);
                        FrameworkElement root = (FrameworkElement)window.Content;
                        if (root.ActualWidth <= 0 || root.ActualHeight <= 0) throw new Exception("No layout.");
                        foreach (Button button in Children<Button>(root).Where(b => b.IsVisible))
                        {
                            Rect rect = button.TransformToAncestor(root).TransformBounds(new Rect(button.RenderSize));
                            if (rect.Left < -1 || rect.Top < -1 || rect.Right > root.ActualWidth + 1 || rect.Bottom > root.ActualHeight + 1)
                                throw new Exception("Clipped control: " + AutomationProperties.GetName(button));
                            if (button.FocusVisualStyle == null || string.IsNullOrEmpty(AutomationProperties.GetName(button)))
                                throw new Exception("Button has no keyboard focus style or accessible name.");
                        }
                        cases++;
                    }
                }

                window.SwitchMode(0);
                Button anchor = Children<Button>((FrameworkElement)window.Content)
                    .First(b => b.IsVisible && AutomationProperties.GetName(b) == "Αναπαραγωγή ή άνοιγμα αρχείου");
                Border surface = (Border)anchor.Template.FindName("bd", anchor);
                Point point = anchor.PointToScreen(new Point(anchor.ActualWidth / 2, anchor.ActualHeight / 2));
                SetCursorPos((int)(point.X - 80), (int)(point.Y + 70));
                Pump(180);
                bool moved = SetCursorPos((int)point.X, (int)point.Y);
                Mouse.Synchronize();
                Pump(1000);
                ToolTip tip = (ToolTip)anchor.ToolTip;
                CursorPosition actual;
                GetCursorPos(out actual);
                if (!anchor.IsMouseOver || ((SolidColorBrush)surface.Background).Color != Color.FromRgb(50, 53, 56) || !tip.IsOpen)
                    throw new Exception("Hover or native tooltip missing: active=" + window.IsActive +
                        " mouse=" + anchor.IsMouseOver + " fill=" + surface.Background + " tooltip=" + tip.IsOpen +
                        " moved=" + moved + " target=" + point + " actual=" + actual.X + "," + actual.Y);
                if (!anchor.Template.Triggers.OfType<MultiTrigger>().Any(t => t.Conditions.Any(c => c.Property == ButtonBase.IsPressedProperty)))
                    throw new Exception("Missing pressed state.");
                if (args.Length != 0) Capture((FrameworkElement)window.Content, tip, args[0]);
                SetCursorPos((int)(point.X - 80), (int)(point.Y + 70));
                Pump(200);
                if (anchor.IsMouseOver || tip.IsOpen)
                    throw new Exception("Hover or tooltip did not clear on leave.");
                Console.WriteLine("MEDIA_LAYOUT_CASES=" + cases + " REAL_MOUSE_HOVER=PASS TOOLTIP=PASS");
                return 0;
            }
            catch (Exception ex) { Console.WriteLine(ex); return 1; }
            finally { window.Close(); SetCursorPos(old.X, old.Y); }
        }

        private static IEnumerable<T> Children<T>(DependencyObject root) where T : DependencyObject
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(root, i);
                if (child is T) yield return (T)child;
                foreach (T nested in Children<T>(child)) yield return nested;
            }
        }

        private static void Pump(int milliseconds)
        {
            DispatcherFrame frame = new DispatcherFrame();
            DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(milliseconds) };
            timer.Tick += delegate { timer.Stop(); frame.Continue = false; };
            timer.Start();
            Dispatcher.PushFrame(frame);
        }

        private static void Capture(FrameworkElement element, ToolTip tip, string path)
        {
            DpiScale dpi = VisualTreeHelper.GetDpi(element);
            Point topLeft = element.PointToScreen(new Point());
            Point tipLeft = tip.PointToScreen(new Point());
            double x = (tipLeft.X - topLeft.X) / dpi.DpiScaleX;
            double y = (tipLeft.Y - topLeft.Y) / dpi.DpiScaleY;
            int width = (int)Math.Ceiling(Math.Max(element.ActualWidth, x + tip.ActualWidth));
            int height = (int)Math.Ceiling(Math.Max(element.ActualHeight, y + tip.ActualHeight));
            DrawingVisual scene = new DrawingVisual();
            using (DrawingContext draw = scene.RenderOpen())
            {
                draw.DrawRectangle(new VisualBrush(element), null, new Rect(0, 0, element.ActualWidth, element.ActualHeight));
                draw.DrawRectangle(new VisualBrush(tip), null, new Rect(x, y, tip.ActualWidth, tip.ActualHeight));
            }
            RenderTargetBitmap bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(scene);
            PngBitmapEncoder encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (FileStream stream = File.Create(path)) encoder.Save(stream);
        }
    }
}
