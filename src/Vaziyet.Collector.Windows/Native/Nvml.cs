using System.Runtime.InteropServices;
using System.Text;

namespace Vaziyet.Collector.Windows.Native;

/// <summary>NVIDIA Management Library — NVIDIA sürücüsüyle gelir (System32\nvml.dll).</summary>
internal static class Nvml
{
    public const int Success = 0;
    public const int TemperatureGpu = 0;

    [DllImport("nvml.dll", EntryPoint = "nvmlInit_v2")] public static extern int Init();
    [DllImport("nvml.dll", EntryPoint = "nvmlShutdown")] public static extern int Shutdown();
    [DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetCount_v2")] public static extern int GetCount(out uint count);
    [DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetHandleByIndex_v2")] public static extern int GetHandle(uint index, out nint device);
    [DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetName")] public static extern int GetName(nint device, byte[] name, uint length);
    [DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetTemperature")] public static extern int GetTemperature(nint device, int sensor, out uint temp);

    public static string Name(nint device)
    {
        var buf = new byte[96];
        if (GetName(device, buf, (uint)buf.Length) != Success) return "";
        var len = Array.IndexOf(buf, (byte)0);
        return Encoding.ASCII.GetString(buf, 0, len < 0 ? buf.Length : len);
    }
}
