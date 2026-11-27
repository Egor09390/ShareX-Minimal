#nullable enable

using ShareX.AvaloniaUI;
using ShareX.HelpersLib;
using SkiaSharp;
using System;
using System.IO;

namespace ShareX;

internal static class MinimalScreenshotProfile
{
    private static bool _folderPickerOpen;

    internal static bool Enabled { get; } = StartupOptions.Portable &&
        File.Exists(Path.Combine(AppContext.BaseDirectory, "Minimal"));

    internal static string Folder
    {
        get
        {
            string? configured = ApplicationState.SettingsOrNull?.CustomScreenshotsPath;
            return string.IsNullOrWhiteSpace(configured)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "скрины")
                : FileHelpers.ExpandFolderVariables(configured);
        }
    }

    internal static string? EnsureFolder()
    {
        if (_folderPickerOpen)
        {
            return null;
        }

        string current = Folder;
        if (Directory.Exists(current))
        {
            return current;
        }

        _folderPickerOpen = true;
        try
        {
            string? selected = FileDialogHelpers.OpenFolder(
                "Папка для скриншотов не найдена. Выберите папку",
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));

            if (string.IsNullOrEmpty(selected) || !Directory.Exists(selected))
            {
                return null;
            }

            ApplicationState.Settings.CustomScreenshotsPath = selected;
            ApplicationState.Settings.Save();
            return selected;
        }
        finally
        {
            _folderPickerOpen = false;
        }
    }

    internal static string? Save(SKBitmap image)
    {
        try
        {
            using SKData png = image.Encode(SKEncodedImageFormat.Png, 100)
                ?? throw new IOException("Не удалось сохранить изображение в PNG.");

            while (EnsureFolder() is string folder)
            {
                try
                {
                    string path = NumberedScreenshotFile.WritePng(folder, png.SaveTo);
                    DebugHelper.WriteLine("Image saved to file: " + path);
                    return path;
                }
                catch (DirectoryNotFoundException) when (!Directory.Exists(folder))
                {
                    // The folder was removed after it was checked. Ask for a new one.
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OverflowException)
        {
            DebugHelper.WriteException(ex);
            MessageBox.Show($"Не удалось сохранить скриншот.\n{ex.Message}", "ShareX Minimal",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        return null;
    }
}
