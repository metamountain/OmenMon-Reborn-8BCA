  //\\   OmenMon: Hardware Monitoring & Control Utility
 //  \\  Copyright © 2023 Piotr Szczepański * License: GPL3
     //  https://omenmon.github.io/
// OmenMon-Reborn additions © 2026 seakyy
//
// GuiDpi — per-monitor DPI scaling for forms laid out in fixed design pixels.
//
// The process is PerMonitorV2-aware (OmenMon.manifest), but WinForms on .NET
// Framework only scales a form itself when the DPI settings are also present in an
// *.exe.config, which this program deliberately does not ship. Without it, moving
// the window to a monitor with a different scale factor had WinForms resize the
// window to the rectangle Windows suggests while leaving every control at its old
// size: going from 125 % to 100 % shrank the window by 20 % and cut off the right
// and bottom of every section.
//
// The rule here: every layout constant is a design pixel at 96 dpi, and every font
// is created so that it renders at its design size at 96 dpi (see DesignFontSize).
// A form is then scaled as a whole — bounds and fonts together, by one ratio — to
// the DPI of the monitor it is on. The window size follows from the same ratio, so
// nothing about the size is stored anywhere but in the layout itself.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using OmenMon.External;

namespace OmenMon.AppGui {

    internal static class GuiDpi {

        // The DPI the layout constants and font sizes are designed for (100 %)
        public const int DesignDpi = 96;

        // Lowest and highest DPI accepted from the system, so that a garbage value in
        // a window message cannot scale the window to nothing or to a wall
        private const int MinDpi = 48;
        private const int MaxDpi = 480;

        // The DPI a form's layout is currently scaled to
        private sealed class State { public int Dpi = DesignDpi; }
        private static readonly ConditionalWeakTable<Form, State> Applied =
            new ConditionalWeakTable<Form, State>();

        // The DPI GDI+ converts font points with. For a per-monitor-aware process this
        // is the system DPI captured at process start and never changes afterwards,
        // whichever monitor a window is on.
        private static float SystemDpiValue;
        public static float SystemDpi {
            get {
                if(SystemDpiValue <= 0) {
                    float dpi = 0;
                    try { dpi = Gui.GetDeviceContextDpi(IntPtr.Zero); } catch { }
                    SystemDpiValue = dpi > 0 ? dpi : DesignDpi;
                }
                return SystemDpiValue;
            }
        }

        // Converts a design font size (pt at 96 dpi) to the point size that renders
        // at that many design pixels, whatever the system DPI was at startup
        public static float DesignFontSize(float points) {
            return points * DesignDpi / SystemDpi;
        }

        // The DPI the owning form of a control is currently laid out for
        public static int Of(Control control) {
            Form form = control != null ? (control as Form ?? control.FindForm()) : null;
            State state;
            return form != null && Applied.TryGetValue(form, out state) ? state.Dpi : DesignDpi;
        }

        // Ratio of a control's current scale to the design scale
        public static float Factor(Control control) {
            return Of(control) / (float) DesignDpi;
        }

        // Converts a design pixel value to the control's current scale
        public static int Px(Control control, int design) {
            return (int) Math.Round(design * Factor(control));
        }

        // The DPI of the monitor a window is on; the system DPI if it cannot be told
        public static int WindowDpi(Form form) {
            try {
                if(form != null && !form.IsDisposed) {
                    int dpi = (int) User32.GetDpiForWindow(form.Handle);
                    if(dpi >= MinDpi && dpi <= MaxDpi)
                        return dpi;
                }
            } catch(EntryPointNotFoundException) {
                // Windows older than 10 1607: only the system DPI exists
            }
            return (int) SystemDpi;
        }

        // Scales a form to the DPI of the monitor it is on, if it is not already.
        // Returns the ratio applied, or 1 if nothing changed.
        public static float Fit(Form form) {
            return Fit(form, WindowDpi(form), null);
        }

        // Scales a form from the DPI it is laid out for to the given one: bounds, fonts
        // and the window size together, by one ratio. When a top-left corner is given
        // (from WM_DPICHANGED), the window is placed there. Either way it is kept on
        // the working area of the screen it ends up on.
        public static float Fit(Form form, int dpi, Point? topLeft) {
            if(form == null || form.IsDisposed)
                return 1F;
            if(dpi < MinDpi || dpi > MaxDpi)
                return 1F;

            State state = Applied.GetOrCreateValue(form);
            float ratio = dpi / (float) state.Dpi;
            if(dpi == state.Dpi) {
                if(topLeft.HasValue)
                    Place(form, topLeft.Value);
                return 1F;
            }

            // Snapshot every font before touching anything. A control without a font
            // of its own reports its parent's, so scaling while walking the tree would
            // scale an inherited font twice: once through the parent, once through
            // the child. Collected first, every control gets exactly one scaled copy.
            var fonts = new List<KeyValuePair<Control, Font>>();
            Collect(form, fonts);
            Size client = form.ClientSize;

            form.SuspendLayout();
            try {
                // Locations and sizes of all child controls
                form.Scale(new SizeF(ratio, ratio));

                // Fonts, sharing one scaled copy per distinct source font
                var scaled = new Dictionary<Font, Font>();
                foreach(var pair in fonts) {
                    Font source = pair.Value;
                    Font target;
                    if(!scaled.TryGetValue(source, out target)) {
                        target = new Font(source.FontFamily, source.Size * ratio,
                            source.Style, source.Unit, source.GdiCharSet, source.GdiVerticalFont);
                        scaled[source] = target;
                    }
                    try { pair.Key.Font = target; } catch { }
                }

                // The window follows the layout. Set explicitly from the size before
                // scaling, so whatever Form.Scale did to the frame does not matter.
                form.ClientSize = new Size(
                    (int) Math.Round(client.Width * ratio),
                    (int) Math.Round(client.Height * ratio));

                state.Dpi = dpi;

            } finally {
                form.ResumeLayout(true);
            }

            Place(form, topLeft ?? form.Location);
            form.Invalidate(true);
            return ratio;
        }

        // Collects each control's effective font, the form's included
        private static void Collect(Control control, List<KeyValuePair<Control, Font>> fonts) {
            if(control.Font != null)
                fonts.Add(new KeyValuePair<Control, Font>(control, control.Font));
            foreach(Control child in control.Controls)
                Collect(child, fonts);
        }

        // Moves a window to the given corner, then pulls it back inside the working
        // area of the screen it lands on, so that the title bar is always reachable
        private static void Place(Form form, Point topLeft) {
            Rectangle area = Screen.FromPoint(topLeft).WorkingArea;
            int x = Math.Max(area.Left, Math.Min(topLeft.X, area.Right - form.Width));
            int y = Math.Max(area.Top, Math.Min(topLeft.Y, area.Bottom - form.Height));
            if(form.Location.X != x || form.Location.Y != y)
                form.Location = new Point(x, y);
        }

        // Reads the suggested window rectangle that WM_DPICHANGED passes in lParam
        public static Point SuggestedTopLeft(IntPtr lParam) {
            User32.RECT rect = (User32.RECT) Marshal.PtrToStructure(lParam, typeof(User32.RECT));
            return new Point(rect.Left, rect.Top);
        }

    }

}
