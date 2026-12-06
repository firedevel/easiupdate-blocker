using System;
using System.Collections.Generic;
using System.IO;

namespace EasiUpdateBlocker;

public sealed class ServiceSnapshot
{
    public bool Exists { get; set; }
}

public static class Inspector
{
    public static List<ServiceSnapshot> ReadAll()
    {
        var list = new List<ServiceSnapshot>();
        foreach (var spec in Catalog.Services)
        {
            list.Add(new ServiceSnapshot { Exists = NativeSvc.Exists(spec.Name) });
        }
        return list;
    }

    /// <summary>任意一棵目录树里出现 *.exe.bak 即视为已禁用。</summary>
    public static bool AnyBakPresent()
    {
        foreach (var root in new[] { Catalog.InstallRoot, Catalog.Root })
        {
            if (!Directory.Exists(root)) continue;
            try
            {
                foreach (var _ in Directory.EnumerateFiles(root, "*.exe.bak", SearchOption.AllDirectories))
                    return true;
            }
            catch { }
        }
        return false;
    }
}
