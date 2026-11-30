using System.Runtime.InteropServices;
using System.Text;

namespace Vaziyet.Collector.Windows.Native;

/// <summary>
/// NVIDIA NVAPI (nvapi64.dll, sürücüyle gelir). Fonksiyonlar kimlik numarasıyla
/// nvapi_QueryInterface üzerinden alınır. Optimus dizüstülerde NVML sıcaklığı 0 döndürürken
/// NVAPI doğru değeri verebiliyor (GTX 960M'de doğrulandı).
/// </summary>
internal static class NvApi
{
    private const uint IdInitialize = 0x0150E828;
    private const uint IdUnload = 0xD22BDD7E;
    private const uint IdEnumPhysicalGpus = 0xE5AC921F;
    private const uint IdGetFullName = 0xCEEE8E9F;
    private const uint IdGetThermalSettings = 0xE3640A56;
    private const int AllSensors = 15;

    [DllImport("nvapi64.dll", EntryPoint = "nvapi_QueryInterface", CallingConvention = CallingConvention.Cdecl)]
    private static extern nint QueryInterface(uint id);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int NoArgs();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int EnumGpus([Out] nint[] handles, out int count);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int GetName(nint gpu, [Out] byte[] name);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int GetThermal(nint gpu, int sensorIndex, ref ThermalSettings settings);

    // NV_GPU_THERMAL_SETTINGS_V2: version, count, 3 x {controller, defMin, defMax, current, target}
    [StructLayout(LayoutKind.Sequential)]
    private struct ThermalSettings
    {
        public uint Version;
        public uint Count;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 15)] public int[] Sensors;
    }

    private static T Fn<T>(uint id) where T : Delegate
    {
        var p = QueryInterface(id);
        if (p == 0) throw new EntryPointNotFoundException($"NVAPI 0x{id:X8}");
        return Marshal.GetDelegateForFunctionPointer<T>(p);
    }

    /// <summary>Başlatır ve fiziksel GPU'ları (ad, tutamaç) döndürür. Başarısızsa istisna atar.</summary>
    public static List<(string Name, nint Handle)> Open()
    {
        if (Fn<NoArgs>(IdInitialize)() != 0) throw new InvalidOperationException("NvAPI_Initialize");
        var handles = new nint[64];
        if (Fn<EnumGpus>(IdEnumPhysicalGpus)(handles, out var count) != 0) return [];
        var getName = Fn<GetName>(IdGetFullName);
        var list = new List<(string, nint)>();
        for (var i = 0; i < count; i++)
        {
            var buf = new byte[64];
            if (getName(handles[i], buf) != 0) continue;
            var end = Array.IndexOf(buf, (byte)0);
            list.Add((Encoding.ASCII.GetString(buf, 0, end < 0 ? buf.Length : end), handles[i]));
        }
        return list;
    }

    public static double? Temperature(nint gpu)
    {
        var s = new ThermalSettings
        {
            Version = (uint)Marshal.SizeOf<ThermalSettings>() | (2u << 16),
            Sensors = new int[15],
        };
        if (Fn<GetThermal>(IdGetThermalSettings)(gpu, AllSensors, ref s) != 0 || s.Count == 0) return null;
        var current = s.Sensors[3]; // ilk sensörün currentTemp alanı
        return current > 0 ? current : null;
    }

    public static void Close()
    {
        try { Fn<NoArgs>(IdUnload)(); } catch { }
    }
}
