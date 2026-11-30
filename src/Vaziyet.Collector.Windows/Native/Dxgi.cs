using System.Runtime.InteropServices;

namespace Vaziyet.Collector.Windows.Native;

/// <summary>
/// DXGI ile ekran kartlarını listeler: ad, VRAM ve LUID.
/// LUID, "GPU Engine" performans sayaçlarındaki örnek adlarıyla eşleştirmek için gerekir.
/// </summary>
internal static class Dxgi
{
    public sealed record Adapter(string Name, uint LuidLow, int LuidHigh,
        long DedicatedVideoMemory, long SharedSystemMemory)
    {
        /// <summary>Sayaç örneklerindeki biçim: luid_0x00000000_0x0000D1B4</summary>
        public string LuidKey => $"luid_0x{LuidHigh:X8}_0x{LuidLow:X8}";
    }

    private const int DXGI_ERROR_NOT_FOUND = unchecked((int)0x887A0002);
    private const uint DXGI_ADAPTER_FLAG_SOFTWARE = 2;

    public static List<Adapter> EnumerateAdapters()
    {
        var list = new List<Adapter>();
        var iid = typeof(IDXGIFactory1).GUID;
        if (CreateDXGIFactory1(ref iid, out var factory) < 0 || factory is null) return list;
        try
        {
            for (uint i = 0; ; i++)
            {
                if (factory.EnumAdapters1(i, out var adapter) == DXGI_ERROR_NOT_FOUND || adapter is null) break;
                try
                {
                    if (adapter.GetDesc1(out var d) < 0) continue;
                    if ((d.Flags & DXGI_ADAPTER_FLAG_SOFTWARE) != 0) continue; // Microsoft Basic Render Driver
                    if (list.Any(a => a.LuidLow == d.LuidLow && a.LuidHigh == d.LuidHigh)) continue;
                    list.Add(new Adapter(d.Description.Trim(), d.LuidLow, d.LuidHigh,
                        (long)d.DedicatedVideoMemory, (long)d.SharedSystemMemory));
                }
                finally { Marshal.ReleaseComObject(adapter); }
            }
        }
        finally { Marshal.ReleaseComObject(factory); }
        return list;
    }

    [DllImport("dxgi.dll")]
    private static extern int CreateDXGIFactory1(ref Guid riid,
        [MarshalAs(UnmanagedType.Interface)] out IDXGIFactory1? factory);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DXGI_ADAPTER_DESC1
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        public uint VendorId, DeviceId, SubSysId, Revision;
        public nuint DedicatedVideoMemory, DedicatedSystemMemory, SharedSystemMemory;
        public uint LuidLow;
        public int LuidHigh;
        public uint Flags;
    }

    // vtable sırası birebir korunmalı (IUnknown → IDXGIObject → IDXGIFactory → IDXGIFactory1)
    [ComImport, Guid("770aae78-f26f-4dba-a829-253c83d1b387"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDXGIFactory1
    {
        [PreserveSig] int SetPrivateData(ref Guid name, uint size, nint data);
        [PreserveSig] int SetPrivateDataInterface(ref Guid name, nint unknown);
        [PreserveSig] int GetPrivateData(ref Guid name, ref uint size, nint data);
        [PreserveSig] int GetParent(ref Guid riid, out nint parent);
        [PreserveSig] int EnumAdapters(uint index, out nint adapter);
        [PreserveSig] int MakeWindowAssociation(nint hwnd, uint flags);
        [PreserveSig] int GetWindowAssociation(out nint hwnd);
        [PreserveSig] int CreateSwapChain(nint device, nint desc, out nint swapChain);
        [PreserveSig] int CreateSoftwareAdapter(nint module, out nint adapter);
        [PreserveSig] int EnumAdapters1(uint index, [MarshalAs(UnmanagedType.Interface)] out IDXGIAdapter1? adapter);
        [PreserveSig] int IsCurrent();
    }

    [ComImport, Guid("29038f61-3839-4626-91fd-086879011a05"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDXGIAdapter1
    {
        [PreserveSig] int SetPrivateData(ref Guid name, uint size, nint data);
        [PreserveSig] int SetPrivateDataInterface(ref Guid name, nint unknown);
        [PreserveSig] int GetPrivateData(ref Guid name, ref uint size, nint data);
        [PreserveSig] int GetParent(ref Guid riid, out nint parent);
        [PreserveSig] int EnumOutputs(uint index, out nint output);
        [PreserveSig] int GetDesc(nint desc);
        [PreserveSig] int CheckInterfaceSupport(ref Guid interfaceName, out long umdVersion);
        [PreserveSig] int GetDesc1(out DXGI_ADAPTER_DESC1 desc);
    }
}
