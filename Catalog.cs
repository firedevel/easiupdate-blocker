namespace EasiUpdateBlocker;

public sealed record ServiceSpec(string Name, string ExePath, bool SelfHeal);

public static class Catalog
{
    public const string Root = @"C:\ProgramData\Seewo";
    public const string InstallRoot = @"C:\Program Files (x86)\Seewo";
    public const int FactoryResetSeconds = 86400;

    /// <summary>停止顺序：保护服务最先，避免它把其它服务拉起来。</summary>
    public static readonly ServiceSpec[] Services =
    {
        new("EasiUpdate3Protect", @"C:\ProgramData\Seewo\Easiupdate3\Easiupdate3\EasiUpdate3Protect.exe", false),
        new("EasiUpdate3", @"C:\ProgramData\Seewo\Easiupdate3\Easiupdate3\EasiUpdate3.exe", true),
        new("EasiUpdate", @"C:\ProgramData\Seewo\Easiupdate\easiupdate\EasiUpdate.exe", false)
    };

    public static string Bak(string exePath) => exePath + ".bak";

    public static void KillProcess(string exePath)
    {
        string name = System.IO.Path.GetFileNameWithoutExtension(exePath);
        foreach (var p in System.Diagnostics.Process.GetProcessesByName(name))
        {
            try { p.Kill(); p.WaitForExit(3000); }
            catch { }
            finally { p.Dispose(); }
        }
    }
}
