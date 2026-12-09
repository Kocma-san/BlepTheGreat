using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace Blep.App.UI;

internal static class DebugConsole
{
    private static bool isOpen = false;
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AllocConsole();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool FreeConsole();

    public static void SetOpen(bool enabled)
    {
        if (isOpen == enabled)
            return;

        if (enabled)
        {
            if (!AllocConsole())
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Failed to allocate new console");

            try
            {
                Console.Title = "BlepTheGreat - Debug";
                var encoding = new UTF8Encoding(false);
                Console.SetOut(new StreamWriter(Console.OpenStandardOutput(), encoding){ AutoFlush = true });
                Console.SetError(new StreamWriter(Console.OpenStandardError(), encoding) { AutoFlush = true });
                isOpen = true;
            }
            catch
            {
                FreeConsole();
                throw;
            }
        }
        else
        {
            Console.Out.Flush();
            Console.Error.Flush();

            if (!FreeConsole())
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Failed to close console");

            Console.SetOut(TextWriter.Null);
            Console.SetError(TextWriter.Null);

            isOpen = false;
        }
    }
}
