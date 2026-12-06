using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace EasiUpdateBlocker;

/// <summary>
/// 禁用 / 恢复编排。零落盘：不写日志、不备份，只改服务配置与文件名。
/// </summary>
public static class Actions
{
    public const string Ok = "✔ ", Warn = "! ", Err = "× ", Info = "· ";

    public static void Disable(Action<string> log)
    {
        log("");
        log("── 1/3 停止并禁用服务（先掐保护服务，防其拉活）");
        foreach (var spec in Catalog.Services) StopAndDisable(spec, log);

        log("");
        log("── 2/3 服务程序改名 *.exe → *.exe.bak");
        foreach (var spec in Catalog.Services) RenameToBak(spec, log);

        log("");
        log("── 3/3 安装目录所有 *update*.exe 改名 *.exe.bak");
        RenameInstallUpdaters(log);

        log("");
        log(Ok + "完成。要还原请点「恢复更新」。");
    }

    public static void Restore(Action<string> log)
    {
        log("");
        log("── 1/2 遍历目录把 *.exe.bak 改回 *.exe");
        RestoreSweep(Catalog.InstallRoot, log);
        RestoreSweep(Catalog.Root, log);

        log("");
        log("── 2/2 服务改回自动启动、还原自愈并启动");
        foreach (var spec in Enumerable.Reverse(Catalog.Services))
        {
            if (!NativeSvc.Exists(spec.Name))
            {
                log(Warn + spec.Name + "：服务注册不存在，跳过。");
                continue;
            }
            try
            {
                NativeSvc.SetStart(spec.Name, 2);
                if (spec.SelfHeal) NativeSvc.SetRecovery(spec.Name, true);
                NativeSvc.Start(spec.Name);
                log(Ok + spec.Name + "：已恢复自动启动。");
            }
            catch (Exception ex)
            {
                log(Err + spec.Name + "：" + ex.Message);
            }
        }

        log("");
        log(Ok + "完成。");
    }

    private static void StopAndDisable(ServiceSpec spec, Action<string> log)
    {
        if (!NativeSvc.Exists(spec.Name))
        {
            log(Info + spec.Name + "：不存在，跳过。");
            return;
        }
        try
        {
            NativeSvc.SetRecovery(spec.Name, false);
            NativeSvc.SetStart(spec.Name, 4);
            NativeSvc.Stop(spec.Name);
            if (NativeSvc.State(spec.Name) == 4) Catalog.KillProcess(spec.ExePath);
            log(Ok + spec.Name + "：已停止并禁用。");
        }
        catch (Exception ex)
        {
            log(Err + spec.Name + "：" + ex.Message);
        }
    }

    private static void RenameToBak(ServiceSpec spec, Action<string> log)
    {
        string exe = spec.ExePath, bak = Catalog.Bak(exe);
        if (!File.Exists(exe))
        {
            log(File.Exists(bak) ? Info + spec.Name + "：已是 .bak。" : Warn + spec.Name + "：找不到 " + exe);
            return;
        }
        for (int attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                Compat.MoveOverwrite(exe, bak);
                log(Ok + spec.Name + "：已改名 " + Path.GetFileName(bak));
                return;
            }
            catch
            {
                if (attempt == 3) { log(Err + spec.Name + "：改名失败，可能被占用。"); return; }
                Catalog.KillProcess(exe);
                Thread.Sleep(400);
            }
        }
    }

    private static void RenameInstallUpdaters(Action<string> log)
    {
        if (!Directory.Exists(Catalog.InstallRoot)) return;
        List<string> files;
        try
        {
            files = Directory.EnumerateFiles(Catalog.InstallRoot, "*.exe", SearchOption.AllDirectories)
                .Where(f => Path.GetFileName(f).IndexOf("update", StringComparison.OrdinalIgnoreCase) >= 0)
                .ToList();
        }
        catch (Exception ex) { log(Err + "枚举安装目录失败：" + ex.Message); return; }

        int done = 0, failed = 0;
        foreach (var file in files)
        {
            string target = file + ".bak";
            if (File.Exists(target)) continue;
            if (TryMove(file, target)) done++;
            else failed++;
        }
        log(Ok + $"安装目录已改名 {done} 个" + (failed > 0 ? $"，失败 {failed} 个。" : "。"));
    }

    private static void RestoreSweep(string root, Action<string> log)
    {
        if (!Directory.Exists(root)) { log(Warn + "未找到 " + root); return; }
        List<string> files;
        try { files = Directory.EnumerateFiles(root, "*.exe.bak", SearchOption.AllDirectories).ToList(); }
        catch (Exception ex) { log(Err + "枚举失败：" + ex.Message); return; }

        int done = 0, failed = 0;
        foreach (var bak in files)
        {
            string exe = bak.Substring(0, bak.Length - 4);
            if (File.Exists(exe))
            {
                log(Warn + "目标已存在，保留 .bak：" + Path.GetFileName(exe));
                failed++;
                continue;
            }
            if (TryMove(bak, exe)) done++;
            else failed++;
        }
        log(Ok + $"{root}：还原 {done} 个" + (failed > 0 ? $"，跳过/失败 {failed} 个。" : "。"));
    }

    private static bool TryMove(string from, string to)
    {
        for (int attempt = 1; attempt <= 2; attempt++)
        {
            try { Compat.MoveOverwrite(from, to); return true; }
            catch
            {
                if (attempt == 2) return false;
                Catalog.KillProcess(from);
                Thread.Sleep(400);
            }
        }
        return false;
    }
}
