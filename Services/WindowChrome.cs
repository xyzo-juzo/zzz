using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace HabitTracker.Services;

/// <summary>Тёмный заголовок окна в Windows 10/11.</summary>
public static class WindowChrome
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    public static void ApplyDarkTitleBar(Window window)
    {
        try
        {
            var handle = new WindowInteropHelper(window).Handle;
            var enabled = 1;

            // 20 — тёмный заголовок в Windows 11, 19 — в Windows 10.
            if (DwmSetWindowAttribute(handle, 20, ref enabled, sizeof(int)) != 0)
            {
                DwmSetWindowAttribute(handle, 19, ref enabled, sizeof(int));
            }
        }
        catch
        {
            // На старых версиях Windows останется стандартный светлый заголовок.
        }
    }
}
