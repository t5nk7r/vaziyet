using System.Runtime.InteropServices;

namespace Vaziyet.Collector.Windows.Native;

/// <summary>Windows Performance Data Helper (pdh.dll) — Görev Yöneticisi'nin kullandığı sayaçlar.</summary>
internal static class Pdh
{
    public const uint PDH_FMT_DOUBLE = 0x00000200;
    public const uint PDH_FMT_NOCAP100 = 0x00008000;
    public const uint PDH_MORE_DATA = 0x800007D2;
    public const uint PDH_CSTATUS_VALID_DATA = 0;
    public const uint PDH_CSTATUS_NEW_DATA = 1;

    [StructLayout(LayoutKind.Explicit)]
    public struct PDH_FMT_COUNTERVALUE
    {
        [FieldOffset(0)] public uint CStatus;
        [FieldOffset(8)] public double DoubleValue;
    }

    [DllImport("pdh.dll", EntryPoint = "PdhOpenQueryW", CharSet = CharSet.Unicode)]
    public static extern uint PdhOpenQuery(string? dataSource, nint userData, out nint query);

    // "English" sürümü: Türkçe Windows'ta da sayaç yolları İngilizce yazılabilir.
    [DllImport("pdh.dll", EntryPoint = "PdhAddEnglishCounterW", CharSet = CharSet.Unicode)]
    public static extern uint PdhAddEnglishCounter(nint query, string fullCounterPath, nint userData, out nint counter);

    [DllImport("pdh.dll")]
    public static extern uint PdhCollectQueryData(nint query);

    [DllImport("pdh.dll")]
    public static extern uint PdhGetFormattedCounterValue(nint counter, uint format, out uint type, out PDH_FMT_COUNTERVALUE value);

    [DllImport("pdh.dll", EntryPoint = "PdhGetFormattedCounterArrayW", CharSet = CharSet.Unicode)]
    public static extern uint PdhGetFormattedCounterArray(nint counter, uint format, ref uint bufferSize, out uint itemCount, nint itemBuffer);

    [DllImport("pdh.dll")]
    public static extern uint PdhCloseQuery(nint query);
}

/// <summary>Tek bir PDH sorgusu; tüm sayaçlar tek Collect çağrısıyla aynı anda örneklenir.</summary>
internal sealed class PdhQuery : IDisposable
{
    private nint _handle;

    public PdhQuery()
    {
        var s = Pdh.PdhOpenQuery(null, 0, out _handle);
        if (s != 0) throw new InvalidOperationException($"PdhOpenQuery başarısız: 0x{s:X8}");
    }

    public PdhCounter? TryAdd(string path)
        => Pdh.PdhAddEnglishCounter(_handle, path, 0, out var c) == 0 ? new PdhCounter(c) : null;

    public void Collect() => Pdh.PdhCollectQueryData(_handle);

    public void Dispose()
    {
        if (_handle != 0) { Pdh.PdhCloseQuery(_handle); _handle = 0; }
    }
}

internal sealed class PdhCounter(nint handle)
{
    private const uint Format = Pdh.PDH_FMT_DOUBLE | Pdh.PDH_FMT_NOCAP100;

    public double? Value()
    {
        if (Pdh.PdhGetFormattedCounterValue(handle, Format, out _, out var v) != 0) return null;
        return v.CStatus is Pdh.PDH_CSTATUS_VALID_DATA or Pdh.PDH_CSTATUS_NEW_DATA ? v.DoubleValue : null;
    }

    /// <summary>Joker (*) örnekli sayaçlar için: örnek adı → değer.</summary>
    public List<(string Name, double Value)> Values()
    {
        var result = new List<(string, double)>();
        uint size = 0;
        var s = Pdh.PdhGetFormattedCounterArray(handle, Format, ref size, out _, 0);
        if (s != Pdh.PDH_MORE_DATA || size == 0) return result;

        var buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            s = Pdh.PdhGetFormattedCounterArray(handle, Format, ref size, out var count, buffer);
            if (s != 0) return result;

            // PDH_FMT_COUNTERVALUE_ITEM_W: { LPWSTR szName; PDH_FMT_COUNTERVALUE FmtValue } = 24 bayt
            const int itemSize = 24;
            for (var i = 0; i < count; i++)
            {
                var item = buffer + i * itemSize;
                var status = (uint)Marshal.ReadInt32(item, 8);
                if (status is not (Pdh.PDH_CSTATUS_VALID_DATA or Pdh.PDH_CSTATUS_NEW_DATA)) continue;
                var name = Marshal.PtrToStringUni(Marshal.ReadIntPtr(item)) ?? "";
                var value = BitConverter.Int64BitsToDouble(Marshal.ReadInt64(item, 16));
                result.Add((name, value));
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
        return result;
    }
}
