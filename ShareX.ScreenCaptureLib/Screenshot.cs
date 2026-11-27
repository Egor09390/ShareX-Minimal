#region License Information (GPL v3)

/*
    ShareX - A program that allows you to take screenshots and share any file type
    Copyright (c) 2007-2026 ShareX Team

    This program is free software; you can redistribute it and/or
    modify it under the terms of the GNU General Public License
    as published by the Free Software Foundation; either version 2
    of the License, or (at your option) any later version.

    This program is distributed in the hope that it will be useful,
    but WITHOUT ANY WARRANTY; without even the implied warranty of
    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
    GNU General Public License for more details.

    You should have received a copy of the GNU General Public License
    along with this program; if not, write to the Free Software
    Foundation, Inc., 51 Franklin Street, Fifth Floor, Boston, MA  02110-1301, USA.

    Optionally you can also view the license at <http://www.gnu.org/licenses/>.
*/

#endregion License Information (GPL v3)

using ShareX.HelpersLib;
using SkiaSharp;
using System;
using System.ComponentModel;
using System.Drawing;
using Bitmap = SkiaSharp.SKBitmap;

namespace ShareX.ScreenCaptureLib
{
    public partial class Screenshot
    {
        public bool CaptureCursor { get; set; } = false;
        public bool CaptureClientArea { get; set; } = false;
        public bool RemoveOutsideScreenArea { get; set; } = true;
        public bool CaptureShadow { get; set; } = false;
        public int ShadowOffset { get; set; } = 20;
        public bool AutoHideTaskbar { get; set; } = false;
        public bool HDRScreenshotColorCorrection { get; set; } = false;
        public bool PreferDesktopDuplication { get; set; }

        public Bitmap CaptureRectangle(Rectangle rect)
        {
            if (RemoveOutsideScreenArea)
            {
                Rectangle bounds = CaptureHelpers.GetScreenBounds();
                rect = Rectangle.Intersect(bounds, rect);
            }

            return CaptureRectangleNative(rect, CaptureCursor);
        }

        public Bitmap CaptureFullscreen()
        {
            Rectangle bounds = CaptureHelpers.GetScreenBounds();

            return CaptureRectangle(bounds);
        }

        public Bitmap CaptureWindow(IntPtr handle)
        {
            if (handle.ToInt32() > 0)
            {
                Rectangle rect;

                if (CaptureClientArea)
                {
                    rect = NativeMethods.GetClientRect(handle);
                }
                else
                {
                    rect = CaptureHelpers.GetWindowRectangle(handle);
                }

                bool isTaskbarHide = false;

                try
                {
                    if (AutoHideTaskbar)
                    {
                        isTaskbarHide = NativeMethods.SetTaskbarVisibilityIfIntersect(false, rect);
                    }

                    return CaptureRectangle(rect);
                }
                finally
                {
                    if (isTaskbarHide)
                    {
                        NativeMethods.SetTaskbarVisibility(true);
                    }
                }
            }

            return null;
        }

        public Bitmap CaptureActiveWindow()
        {
            IntPtr handle = NativeMethods.GetForegroundWindow();

            return CaptureWindow(handle);
        }

        public Bitmap CaptureActiveMonitor()
        {
            Rectangle bounds = CaptureHelpers.GetActiveScreenBounds();

            return CaptureRectangle(bounds);
        }

        private Bitmap CaptureRectangleNative(Rectangle rect, bool captureCursor = false)
        {
            IntPtr handle = NativeMethods.GetDesktopWindow();
            return CaptureRectangleNative(handle, rect, captureCursor);
        }

        private Bitmap CaptureRectangleNative(IntPtr handle, Rectangle rect, bool captureCursor = false)
        {
            if (rect.Width == 0 || rect.Height == 0)
            {
                return null;
            }

            if (PreferDesktopDuplication)
            {
                Bitmap directXBitmap = TryCaptureViaDesktopDuplication(handle, rect);
                if (directXBitmap != null)
                {
                    DrawCursor(directXBitmap, rect, captureCursor);
                    return directXBitmap;
                }
            }

            if (!HDRScreenshotColorCorrection)
            {
                return CaptureRectangleGDI(handle, rect, captureCursor);
            }

            Bitmap hdrBitmap = CaptureRectangleWithHdrCorrection(handle, rect);
            DrawCursor(hdrBitmap, rect, captureCursor);
            return hdrBitmap;
        }

        private Bitmap CaptureRectangleWithHdrCorrection(IntPtr handle, Rectangle rect)
        {
            Bitmap bitmap = CaptureRectangleGDI(handle, rect, false);
            if (HDRScreenshotColorCorrection)
            {
                try { HDRScreenCapture.ApplyColorCorrection(bitmap, rect); }
                catch (Exception e) { DebugHelper.WriteException(e, "HDR screenshot color correction failed."); }
            }

            return bitmap;
        }

        private Bitmap TryCaptureViaDesktopDuplication(IntPtr desktopWindow, Rectangle rect)
        {
            // A game can keep presenting to its monitor while GDI sees the desktop behind it.
            // Take the game monitor first. Keep the other monitors in a full-desktop capture.
            Rectangle foregroundMonitor = CaptureHelpers.GetScreenBounds(NativeMethods.GetForegroundWindow(), false);
            Rectangle directXArea = Rectangle.Intersect(rect, foregroundMonitor);
            if (directXArea.Width <= 0 || directXArea.Height <= 0)
            {
                return null;
            }

            Bitmap directXBitmap = SkiaImageHelpers.CreateBitmap(directXArea.Width, directXArea.Height);
            bool captured;
            try
            {
                captured = HDRScreenCapture.ApplyDesktopDuplication(directXBitmap, directXArea, HDRScreenshotColorCorrection);
            }
            catch (Exception ex)
            {
                DebugHelper.WriteException(ex, "DXGI desktop capture unavailable.");
                captured = false;
            }

            if (!captured)
            {
                directXBitmap.Dispose();
                DebugHelper.WriteLine("DXGI desktop capture did not return a frame. Falling back to GDI.");
                return null;
            }

            DebugHelper.WriteLine("Captured foreground display via DXGI Desktop Duplication.");
            if (directXArea == rect)
            {
                return directXBitmap;
            }

            using (directXBitmap)
            {
                Bitmap desktop;
                try
                {
                    desktop = CaptureRectangleWithHdrCorrection(desktopWindow, rect);
                }
                catch (Win32Exception ex)
                {
                    DebugHelper.WriteException(ex, "GDI capture unavailable for the surrounding desktop.");
                    desktop = SkiaImageHelpers.CreateBitmap(rect.Width, rect.Height, Color.Black);
                }

                using SKCanvas canvas = new(desktop);
                canvas.DrawBitmap(directXBitmap, directXArea.X - rect.X, directXArea.Y - rect.Y);
                return desktop;
            }
        }

        private static void DrawCursor(Bitmap bitmap, Rectangle rect, bool captureCursor)
        {
            if (captureCursor)
            {
                try { new CursorData().DrawCursor(bitmap, rect.Location); }
                catch (Exception ex) { DebugHelper.WriteException(ex, "Cursor capture failed."); }
            }
        }

        private Bitmap CaptureRectangleGDI(IntPtr handle, Rectangle rect, bool captureCursor)
        {
            return WindowsImageInterop.Capture(rect, captureCursor ? dc =>
            {
                try { new CursorData().DrawCursor(dc, rect.Location); }
                catch (Exception exception) { DebugHelper.WriteException(exception, "Cursor capture failed."); }
            }
            : null, handle);
        }
    }
}
