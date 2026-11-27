#nullable enable

using System;
using System.Globalization;
using System.IO;

namespace ShareX;

internal static class NumberedScreenshotFile
{
    internal static string WritePng(string folder, Action<Stream> write)
    {
        long latest = 0;
        foreach (string path in Directory.EnumerateFiles(folder, "*.png"))
        {
            if (long.TryParse(Path.GetFileNameWithoutExtension(path), NumberStyles.None, CultureInfo.InvariantCulture, out long number))
            {
                latest = Math.Max(latest, number);
            }
        }

        string temporaryPath = Path.Combine(folder, $".sharex-{Guid.NewGuid():N}.tmp");
        try
        {
            using (FileStream stream = new(temporaryPath, FileMode.CreateNew, FileAccess.Write))
            {
                write(stream);
            }

            while (true)
            {
                latest = checked(latest + 1);
                string target = Path.Combine(folder, latest.ToString(CultureInfo.InvariantCulture) + ".png");
                try
                {
                    File.Move(temporaryPath, target);
                    return target;
                }
                catch (IOException) when (Path.Exists(target))
                {
                    // A concurrent save claimed this number.
                }
            }
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }
}
