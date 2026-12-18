using System;
using System.Runtime.InteropServices;
using System.Threading;
using InstagramRuntime.Core.Abstractions;

namespace InstagramRuntime.Windows;

/// <summary>
/// Windows clipboard access via user32/kernel32 P/Invoke. The Win32 clipboard
/// requires an STA thread; calling from an MTA thread throws a clear
/// <see cref="InvalidOperationException"/> instead of failing obscurely.
/// </summary>
public sealed class ClipboardService : IClipboardService
{
    private const uint CfUnicodeText = 13;
    private const uint GmemMoveable = 0x0002;

    public string GetText()
    {
        EnsureStaThread();

        for (int attempt = 0; attempt < 5; attempt++)
        {
            if (!OpenClipboard(IntPtr.Zero))
            {
                Thread.Sleep(50);
                continue;
            }

            try
            {
                IntPtr handle = GetClipboardData(CfUnicodeText);
                if (handle == IntPtr.Zero)
                {
                    return string.Empty;
                }

                IntPtr pointer = GlobalLock(handle);
                if (pointer == IntPtr.Zero)
                {
                    return string.Empty;
                }

                try
                {
                    return Marshal.PtrToStringUni(pointer) ?? string.Empty;
                }
                finally
                {
                    GlobalUnlock(pointer);
                }
            }
            finally
            {
                CloseClipboard();
            }
        }

        throw new InvalidOperationException("The clipboard is currently locked by another application. Please try again.");
    }

    public void SetText(string text)
    {
        EnsureStaThread();
        text ??= string.Empty;

        for (int attempt = 0; attempt < 5; attempt++)
        {
            if (!OpenClipboard(IntPtr.Zero))
            {
                Thread.Sleep(50);
                continue;
            }

            try
            {
                if (!EmptyClipboard())
                {
                    throw new InvalidOperationException("Failed to empty the clipboard.");
                }

                int byteCount = (text.Length + 1) * 2;
                IntPtr memory = GlobalAlloc(GmemMoveable, (UIntPtr)byteCount);
                if (memory == IntPtr.Zero)
                {
                    throw new InvalidOperationException("Failed to allocate clipboard memory.");
                }

                IntPtr pointer = GlobalLock(memory);
                if (pointer == IntPtr.Zero)
                {
                    GlobalFree(memory);
                    throw new InvalidOperationException("Failed to lock clipboard memory.");
                }

                try
                {
                    Marshal.Copy(text.ToCharArray(), 0, pointer, text.Length);
                    Marshal.WriteInt16(pointer, text.Length * 2, 0);
                }
                finally
                {
                    GlobalUnlock(pointer);
                }

                if (SetClipboardData(CfUnicodeText, memory) == IntPtr.Zero)
                {
                    GlobalFree(memory);
                    throw new InvalidOperationException("Failed to set clipboard data.");
                }

                return;
            }
            finally
            {
                CloseClipboard();
            }
        }

        throw new InvalidOperationException("The clipboard is currently locked by another application. Please try again.");
    }

    private static void EnsureStaThread()
    {
        if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
        {
            throw new InvalidOperationException(
                "Clipboard access requires a single-threaded apartment (STA) thread. " +
                "Call this from the UI thread.");
        }
    }

    [DllImport("user32.dll")]
    private static extern bool OpenClipboard(IntPtr hWndNewOwner);

    [DllImport("user32.dll")]
    private static extern bool CloseClipboard();

    [DllImport("user32.dll")]
    private static extern bool EmptyClipboard();

    [DllImport("user32.dll")]
    private static extern IntPtr GetClipboardData(uint uFormat);

    [DllImport("user32.dll")]
    private static extern IntPtr SetClipboardData(uint uFormat, IntPtr hMem);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GlobalAlloc(uint uFlags, UIntPtr dwBytes);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GlobalLock(IntPtr hMem);

    [DllImport("kernel32.dll")]
    private static extern bool GlobalUnlock(IntPtr hMem);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GlobalFree(IntPtr hMem);
}
