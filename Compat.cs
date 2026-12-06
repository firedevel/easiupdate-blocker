using System;
using System.IO;
using Microsoft.Win32;

namespace EasiUpdateBlocker;

internal static class Compat
{
    /// <summary>net48 没有 File.Move 的覆盖重载。</summary>
    public static void MoveOverwrite(string source, string target)
    {
        if (File.Exists(target))
        {
            File.SetAttributes(target, FileAttributes.Normal);
            File.Delete(target);
        }
        File.Move(source, target);
    }
}
