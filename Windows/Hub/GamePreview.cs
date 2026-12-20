using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using WinRT;

// Only the foreground game HWND is captured. No whole-display fallback.
sealed class GamePreview : IDisposable
{
    [DllImport("d3d11.dll")]
    static extern int D3D11CreateDevice(nint adapter, int type, nint software, uint flags, nint levels, uint count, uint sdk, out nint device, out int level, out nint context);
    [DllImport("d3d11.dll")]
    static extern int CreateDirect3D11DeviceFromDXGIDevice(nint dxgi, out nint device);
    [ComImport, Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IItemInterop
    {
        nint CreateForWindow(nint hwnd, ref Guid iid);
        nint CreateForMonitor(nint monitor, ref Guid iid);
    }
    static IDirect3DDevice Device()
    {
        nint gpu = 0, context = 0, dxgi = 0, device = 0;
        try
        {
            Marshal.ThrowExceptionForHR(D3D11CreateDevice(0, 1, 0, 32, 0, 0, 7, out gpu, out _, out context));
            var iid = new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(gpu, ref iid, out dxgi));
            Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(dxgi, out device));
            return MarshalInterface<IDirect3DDevice>.FromAbi(device);
        }
        finally { foreach (var h in new[] { device, dxgi, context, gpu }) if (h != 0) Marshal.Release(h); }
    }
    readonly nint window;
    readonly int pid;
    IDirect3DDevice? device; Direct3D11CaptureFramePool? pool; GraphicsCaptureSession? session;
    public volatile byte[]? latest;
    volatile bool done; int busy; long next;
    public GamePreview(nint hwnd, int id)
    {
        window = hwnd; pid = id;
        if (!Focused() || !GraphicsCaptureSession.IsSupported()) return;
        try
        {
            var iid = new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760");
            var ptr = GraphicsCaptureItem.As<IItemInterop>().CreateForWindow(hwnd, ref iid);
            GraphicsCaptureItem item;
            try { item = GraphicsCaptureItem.FromAbi(ptr); } finally { Marshal.Release(ptr); }
            if (item.Size.Width < 160 || item.Size.Height < 90 || !Focused()) return;
            device = Device(); pool = Direct3D11CaptureFramePool.CreateFreeThreaded(device, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, item.Size);
            session = pool.CreateCaptureSession(item); session.IsCursorCaptureEnabled = false;
            pool.FrameArrived += Frame; session.StartCapture();
        }
        catch { Dispose(); throw; }
    }
    bool Focused() => !done && Native.GetForegroundWindow() == window && Native.Pid(window) == pid && !Native.IsIconic(window);
    async void Frame(Direct3D11CaptureFramePool frames, object _)
    {
        bool lockTaken = false;
        try
        {
            using var f = frames.TryGetNextFrame();
            if (f == null || Environment.TickCount64 < Interlocked.Read(ref next) || !Focused() || Interlocked.Exchange(ref busy, 1) != 0) return;
            lockTaken = true; Interlocked.Exchange(ref next, Environment.TickCount64 + 2200);
            var w = f.ContentSize.Width; var h = f.ContentSize.Height;
            if (w < 160 || h < 90) return;
            if (device != null && (w != f.Surface.Description.Width || h != f.Surface.Description.Height))
            {
                frames.Recreate(device, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, f.ContentSize); Interlocked.Exchange(ref next, 0); return;
            }
            using var bitmap = await SoftwareBitmap.CreateCopyFromSurfaceAsync(f.Surface, BitmapAlphaMode.Ignore);
            if (done || w > bitmap.PixelWidth || h > bitmap.PixelHeight) return;
            using var output = new InMemoryRandomAccessStream();
            var encode = await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, output);
            encode.SetSoftwareBitmap(bitmap);
            double scale = Math.Min(1d, Math.Min(880d / bitmap.PixelWidth, 550d / bitmap.PixelHeight));
            encode.BitmapTransform.ScaledWidth = (uint)(bitmap.PixelWidth * scale);
            encode.BitmapTransform.ScaledHeight = (uint)(bitmap.PixelHeight * scale);
            await encode.FlushAsync();
            if (done || output.Size < 1800 || output.Size > 4000000) return;
            using var reader = new DataReader(output.GetInputStreamAt(0));
            var count = await reader.LoadAsync((uint)output.Size); var bytes = new byte[count]; reader.ReadBytes(bytes);
            if (!done && Useful(bytes)) latest = bytes;
        }
        catch (Exception e) { if (!done && latest == null) { Interlocked.Exchange(ref next, Environment.TickCount64 + 30000); Env.Log(e); } }
        finally { if (lockTaken) Interlocked.Exchange(ref busy, 0); }
    }
    static bool Useful(byte[] jpeg)
    {
        using var mem = new MemoryStream(jpeg); using var img = new Bitmap(mem);
        int lo = 765, hi = 0;
        for (int i = 1; i <= 12; i++) for (int j = 1; j <= 8; j++)
            {
                var color = img.GetPixel(img.Width * i / 13, img.Height * j / 9);
                int sum = color.R + color.B + color.G; lo = Math.Min(lo, sum); hi = Math.Max(hi, sum);
            }
        return hi - lo > 40;
    }
    public void Dispose()
    {
        done = true;
        if (pool != null) pool.FrameArrived -= Frame;
        session?.Dispose(); pool?.Dispose(); device?.Dispose();
    }
}
