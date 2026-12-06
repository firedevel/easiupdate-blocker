using System;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace EasiUpdateBlocker;

/// <summary>服务原生接口：状态、启动类型、启停、故障恢复策略。</summary>
internal static class NativeSvc
{
    private const int SC_MANAGER_ALL_ACCESS = 0xF003F;
    private const int SERVICE_ALL_ACCESS = 0xF01FF;
    private const int SERVICE_CONTROL_STOP = 0x00000001;
    private const int SERVICE_CONFIG_FAILURE_ACTIONS = 2;

    private const string ServicesRoot = @"SYSTEM\CurrentControlSet\Services\";

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr OpenSCManager(string machine, string database, int access);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr OpenService(IntPtr scm, string name, int access);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool CloseServiceHandle(IntPtr handle);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool ControlService(IntPtr service, int control, IntPtr status);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool StartService(IntPtr service, int argc, IntPtr argv);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool ChangeServiceConfig(IntPtr service, int type, int start, int errorControl,
        IntPtr binaryPath, IntPtr loadOrderGroup, IntPtr tagId, IntPtr dependencies, IntPtr startName,
        IntPtr displayName, IntPtr password);

    [StructLayout(LayoutKind.Sequential)]
    private struct SERVICE_STATUS
    {
        public int ServiceType, CurrentState, ControlsAccepted, Win32ExitCode, ServiceSpecificExitCode,
            CheckPoint, WaitHint;
    }

    private static T WithService<T>(string name, int access, Func<IntPtr, T> action, T fallback)
    {
        IntPtr scm = OpenSCManager(null, null, SC_MANAGER_ALL_ACCESS);
        if (scm == IntPtr.Zero) return fallback;
        try
        {
            IntPtr svc = OpenService(scm, name, access);
            if (svc == IntPtr.Zero) return fallback;
            try { return action(svc); }
            finally { CloseServiceHandle(svc); }
        }
        finally { CloseServiceHandle(scm); }
    }

    public static bool Exists(string name)
        => WithService(name, SERVICE_ALL_ACCESS, _ => true, false);

    public static int State(string name)
        => WithService(name, 0x0005 /* SERVICE_QUERY_STATUS */, svc =>
        {
            var status = new SERVICE_STATUS();
            return QueryServiceStatus(svc, out status) ? status.CurrentState : 0;
        }, 0);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool QueryServiceStatus(IntPtr service, out SERVICE_STATUS status);

    public static void SetStart(string name, int start)
        => WithService(name, SERVICE_ALL_ACCESS, svc =>
        {
            if (!ChangeServiceConfig(svc, -1, start, -1, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero,
                    IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero))
                throw new InvalidOperationException("设置启动类型失败：" + name);
            return true;
        }, false);

    public static void Stop(string name)
        => WithService(name, SERVICE_ALL_ACCESS, svc =>
        {
            var status = new SERVICE_STATUS();
            QueryServiceStatus(svc, out status);
            if (status.CurrentState != 1) ControlService(svc, SERVICE_CONTROL_STOP, IntPtr.Zero);
            return true;
        }, false);

    public static void Start(string name)
        => WithService(name, SERVICE_ALL_ACCESS, svc =>
        {
            var status = new SERVICE_STATUS();
            QueryServiceStatus(svc, out status);
            if (status.CurrentState != 4 && !StartService(svc, 0, IntPtr.Zero))
                throw new InvalidOperationException("启动服务失败：" + name);
            return true;
        }, false);

    /// <summary>写入原厂恢复策略：失败 20 秒后重启，3 次，86400 秒后重置。</summary>
    public static void SetRecovery(string name, bool enabled)
    {
        using (var key = Registry.LocalMachine.OpenSubKey(ServicesRoot + name, true))
        {
            if (key == null) return;
            if (!enabled)
            {
                key.SetValue("FailureActions", new byte[16], RegistryValueKind.Binary);
                return;
            }

            using (var ms = new System.IO.MemoryStream())
            using (var writer = new System.IO.BinaryWriter(ms))
            {
                writer.Write(Catalog.FactoryResetSeconds);  // dwResetPeriod
                writer.Write((ushort)0);                    // lpRebootMsg = L""
                writer.Write((ushort)0);                    // lpCommand = L""
                writer.Write(3);                            // cActions
                for (int i = 0; i < 3; i++)
                {
                    writer.Write(1);        // SC_ACTION_RESTART
                    writer.Write(20000);    // 20 秒
                }
                writer.Flush();
                key.SetValue("FailureActions", ms.ToArray(), RegistryValueKind.Binary);
            }
        }
    }
}
