using global::Windows.Win32;
using global::Windows.Win32.Foundation;
using global::Windows.Win32.Graphics.Direct2D;
using global::Windows.Win32.Graphics.Direct2D.Common;
using global::Windows.Win32.Graphics.Direct3D;
using global::Windows.Win32.Graphics.Direct3D11;
using global::Windows.Win32.Graphics.DirectComposition;
using global::Windows.Win32.Graphics.Dxgi;
using global::Windows.Win32.Graphics.Dxgi.Common;
using global::Windows.Win32.System.Com;

namespace BlackOrbital.App;

/// <summary>
/// Tout ce qui vit sur la carte graphique : Direct3D 11 pour la scène, Direct2D pour poser le texte DirectWrite,
/// DirectComposition pour l'afficher. Créé à l'ouverture, entièrement libéré à la fermeture.
/// </summary>
internal sealed unsafe class Renderer : IDisposable
{
    private const uint SdkVersion = 7; // D3D11_SDK_VERSION, valeur fixe de d3d11.h
    private readonly int _width, _height;
    private ID3D11Device* _device;
    private ID3D11DeviceContext* _context;
    private IDXGISwapChain2* _swapChain;
    private ID3D11Texture2D* _backBuffer;
    private ID3D11RenderTargetView* _target;
    private ID3D11VertexShader* _vertexShader;
    private ID3D11PixelShader* _pixelShader;
    private ID3D11Buffer* _constants;
    private ID2D1Factory1* _drawFactory;
    private ID2D1Device* _drawDevice;
    private ID2D1DeviceContext* _draw;
    private ID2D1Bitmap1* _drawTarget;
    private ID2D1SolidColorBrush* _brush;
    private IDCompositionDevice* _composition;
    private IDCompositionTarget* _compositionTarget;
    private IDCompositionVisual* _visual;
    private HANDLE _frameReady;

    public Renderer(HWND window, int width, int height, float scale, bool software)
    {
        (_width, _height) = (width, height);
        try
        {
            CreateDevice(software);
            CreateSwapChain();
            CreateShaders();
            CreateDrawing(scale);
            CreateComposition(window);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>Signalé par Windows quand l'écran est prêt pour l'image suivante.</summary>
    public HANDLE FrameReady => _frameReady;
    public ID2D1DeviceContext* Drawing => _draw;
    public ID2D1SolidColorBrush* Brush => _brush;
    public string Adapter { get; private set; } = "";

    /// <summary>Références restantes sur le périphérique après libération. Doit valoir 0.</summary>
    public uint LeakedReferences { get; private set; }

    /// <summary>Attend que Windows accepte une nouvelle image. Chaque image envoyée doit consommer exactement un signal.</summary>
    public bool WaitUntilReady(uint milliseconds) => PInvoke.WaitForSingleObject(_frameReady, milliseconds) == WAIT_EVENT.WAIT_OBJECT_0;

    /// <summary>
    /// Attend la fin de l'image en cours. Obligatoire avant de cacher la fenêtre et de libérer : sinon le moteur graphique
    /// attend un tampon que Windows ne rendra jamais, et le lanceur se fige.
    /// </summary>
    /// <returns>Faux si la carte graphique n'a pas répondu à temps.</returns>
    public bool Finish()
    {
        const int timeoutMs = 2000;
        if (!WaitUntilReady(timeoutMs)) return false;
        ID3D11Query* query = null;
        try
        {
            var description = new D3D11_QUERY_DESC { Query = D3D11_QUERY.D3D11_QUERY_EVENT };
            _device->CreateQuery(&description, &query);
            _context->End((ID3D11Asynchronous*)query);
            BOOL done = false;
            var start = System.Diagnostics.Stopwatch.GetTimestamp();
            while (true)
            {
                _context->GetData((ID3D11Asynchronous*)query, &done, (uint)sizeof(BOOL), 0);
                if (done) return true;
                if (System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds > timeoutMs) return false;
                Thread.Sleep(0);
            }
        }
        finally
        {
            Com.Release(ref query);
        }
    }

    /// <summary>Dessine la scène, puis prépare la couche de texte. Le texte se dessine entre Begin et End.</summary>
    public void Begin(ReadOnlySpan<float> constants)
    {
        fixed (float* data = constants) _context->UpdateSubresource((ID3D11Resource*)_constants, 0, null, data, 0, 0);

        // Direct2D partage le même contexte : l'état est reposé à chaque image.
        var target = _target;
        var buffer = _constants;
        var viewport = new D3D11_VIEWPORT { Width = _width, Height = _height, MaxDepth = 1 };
        _context->OMSetRenderTargets(1, &target, null);
        _context->RSSetViewports(1, &viewport);
        _context->IASetPrimitiveTopology(D3D_PRIMITIVE_TOPOLOGY.D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
        _context->VSSetShader(_vertexShader, null, 0);
        _context->PSSetShader(_pixelShader, null, 0);
        _context->PSSetConstantBuffers(0, 1, &buffer);
        _context->Draw(3, 0);

        _draw->BeginDraw();
    }

    /// <summary>Termine le texte et envoie l'image à l'écran. Lève une exception si la carte graphique est perdue.</summary>
    /// <param name="capture">Si présent, reçoit une copie de l'image au format BGRA.</param>
    /// <param name="show">Faux pour une répétition : l'image est calculée, mais jamais envoyée à l'écran.</param>
    public void End(byte[]? capture = null, bool show = true)
    {
        _draw->EndDraw(null, null).ThrowOnFailure();
        if (capture is not null) Capture(capture);
        if (show) _swapChain->Present(1, 0).ThrowOnFailure();
    }

    public void Dispose()
    {
        try
        {
            if (_compositionTarget != null)
            {
                _compositionTarget->SetRoot(null);
                _composition->Commit();
            }
        }
        catch (Exception e)
        {
            // Carte graphique perdue : Windows refuse ce dernier envoi. Tout le reste doit quand même être libéré.
            AppFiles.Log($"Détachement refusé : {e.Message}");
        }
        Com.Release(ref _visual);
        Com.Release(ref _compositionTarget);
        Com.Release(ref _composition);

        if (_draw != null) _draw->SetTarget(null);
        Com.Release(ref _brush);
        Com.Release(ref _drawTarget);
        Com.Release(ref _draw);
        Com.Release(ref _drawDevice);
        Com.Release(ref _drawFactory);

        if (_context != null) _context->ClearState();
        Com.Release(ref _constants);
        Com.Release(ref _pixelShader);
        Com.Release(ref _vertexShader);
        Com.Release(ref _target);
        Com.Release(ref _backBuffer);
        if (_context != null) _context->Flush();
        if (!_frameReady.IsNull) PInvoke.CloseHandle(_frameReady);
        _frameReady = default;
        Com.Release(ref _swapChain);
        Com.Release(ref _context);
        LeakedReferences = Com.Release(ref _device);
    }

    private void CreateDevice(bool software)
    {
        var result = TryCreateDevice(software ? D3D_DRIVER_TYPE.D3D_DRIVER_TYPE_WARP : D3D_DRIVER_TYPE.D3D_DRIVER_TYPE_HARDWARE);
        // Sans carte graphique utilisable, Windows sait dessiner avec le processeur.
        if (result.Failed && !software) result = TryCreateDevice(D3D_DRIVER_TYPE.D3D_DRIVER_TYPE_WARP);
        result.ThrowOnFailure();
    }

    private HRESULT TryCreateDevice(D3D_DRIVER_TYPE type)
    {
        var level = D3D_FEATURE_LEVEL.D3D_FEATURE_LEVEL_11_0;
        ID3D11Device* device = null;
        ID3D11DeviceContext* context = null;
        var result = PInvoke.D3D11CreateDevice(null, type, default, D3D11_CREATE_DEVICE_FLAG.D3D11_CREATE_DEVICE_BGRA_SUPPORT,
            &level, 1, SdkVersion, &device, null, &context);
        _device = device;
        _context = context;
        return result;
    }

    private void CreateSwapChain()
    {
        IDXGIDevice1* dxgi = null;
        IDXGIAdapter* adapter = null;
        IDXGIFactory2* factory = null;
        IDXGISwapChain1* chain = null;
        try
        {
            Query(_device, out dxgi);
            dxgi->GetAdapter(&adapter);
            Adapter = adapter->GetDesc().Description.ToString();
            fixed (Guid* id = &IDXGIFactory2.IID_Guid) adapter->GetParent(id, (void**)&factory);

            var description = new DXGI_SWAP_CHAIN_DESC1
            {
                Width = (uint)_width,
                Height = (uint)_height,
                Format = DXGI_FORMAT.DXGI_FORMAT_B8G8R8A8_UNORM,
                SampleDesc = new() { Count = 1 },
                BufferUsage = DXGI_USAGE.DXGI_USAGE_RENDER_TARGET_OUTPUT,
                BufferCount = 2,
                Scaling = DXGI_SCALING.DXGI_SCALING_STRETCH,
                SwapEffect = DXGI_SWAP_EFFECT.DXGI_SWAP_EFFECT_FLIP_DISCARD,
                AlphaMode = DXGI_ALPHA_MODE.DXGI_ALPHA_MODE_IGNORE,
                Flags = DXGI_SWAP_CHAIN_FLAG.DXGI_SWAP_CHAIN_FLAG_FRAME_LATENCY_WAITABLE_OBJECT
            };
            factory->CreateSwapChainForComposition((IUnknown*)_device, &description, null, &chain);
            Query(chain, out _swapChain);
            _swapChain->SetMaximumFrameLatency(1);
            _frameReady = _swapChain->GetFrameLatencyWaitableObject();

            ID3D11Texture2D* buffer = null;
            fixed (Guid* id = &ID3D11Texture2D.IID_Guid) _swapChain->GetBuffer(0, id, (void**)&buffer);
            _backBuffer = buffer;
            ID3D11RenderTargetView* target = null;
            _device->CreateRenderTargetView((ID3D11Resource*)_backBuffer, null, &target);
            _target = target;
        }
        finally
        {
            Com.Release(ref chain);
            Com.Release(ref factory);
            Com.Release(ref adapter);
            Com.Release(ref dxgi);
        }
    }

    private void CreateShaders()
    {
        ID3D11VertexShader* vertex = null;
        ID3D11PixelShader* pixel = null;
        ID3D11Buffer* constants = null;
        var code = Resources.Get("SceneVertex.cso");
        fixed (byte* bytes = code) _device->CreateVertexShader(bytes, (nuint)code.Length, null, &vertex);
        _vertexShader = vertex;
        code = Resources.Get("ScenePixel.cso");
        fixed (byte* bytes = code) _device->CreatePixelShader(bytes, (nuint)code.Length, null, &pixel);
        _pixelShader = pixel;

        var description = new D3D11_BUFFER_DESC
        {
            ByteWidth = Core.SceneConstants.FloatCount * sizeof(float),
            Usage = D3D11_USAGE.D3D11_USAGE_DEFAULT,
            BindFlags = D3D11_BIND_FLAG.D3D11_BIND_CONSTANT_BUFFER
        };
        _device->CreateBuffer(&description, null, &constants);
        _constants = constants;
    }

    private void CreateDrawing(float scale)
    {
        ID2D1Factory1* factory = null;
        fixed (Guid* id = &ID2D1Factory1.IID_Guid)
            PInvoke.D2D1CreateFactory(D2D1_FACTORY_TYPE.D2D1_FACTORY_TYPE_SINGLE_THREADED, id, null, (void**)&factory).ThrowOnFailure();
        _drawFactory = factory;

        IDXGIDevice1* dxgi = null;
        IDXGISurface* surface = null;
        try
        {
            Query(_device, out dxgi);
            ID2D1Device* device = null;
            _drawFactory->CreateDevice((IDXGIDevice*)dxgi, &device);
            _drawDevice = device;
            ID2D1DeviceContext* draw = null;
            _drawDevice->CreateDeviceContext(D2D1_DEVICE_CONTEXT_OPTIONS.D2D1_DEVICE_CONTEXT_OPTIONS_NONE, &draw);
            _draw = draw;

            Query(_backBuffer, out surface);
            var properties = new D2D1_BITMAP_PROPERTIES1
            {
                pixelFormat = new() { format = DXGI_FORMAT.DXGI_FORMAT_B8G8R8A8_UNORM, alphaMode = D2D1_ALPHA_MODE.D2D1_ALPHA_MODE_IGNORE },
                dpiX = 96 * scale,
                dpiY = 96 * scale,
                bitmapOptions = D2D1_BITMAP_OPTIONS.D2D1_BITMAP_OPTIONS_TARGET | D2D1_BITMAP_OPTIONS.D2D1_BITMAP_OPTIONS_CANNOT_DRAW
            };
            ID2D1Bitmap1* target = null;
            _draw->CreateBitmapFromDxgiSurface(surface, &properties, &target);
            _drawTarget = target;
        }
        finally
        {
            Com.Release(ref surface);
            Com.Release(ref dxgi);
        }

        _draw->SetTarget((ID2D1Image*)_drawTarget);
        _draw->SetDpi(96 * scale, 96 * scale);
        // Lissage en niveaux de gris : le lissage coloré frange le texte sur les sous-pixels d'un OLED.
        _draw->SetTextAntialiasMode(D2D1_TEXT_ANTIALIAS_MODE.D2D1_TEXT_ANTIALIAS_MODE_GRAYSCALE);
        var white = new D2D1_COLOR_F { r = 1, g = 1, b = 1, a = 1 };
        ID2D1SolidColorBrush* brush = null;
        _draw->CreateSolidColorBrush(&white, null, &brush);
        _brush = brush;
    }

    private void CreateComposition(HWND window)
    {
        IDXGIDevice1* dxgi = null;
        try
        {
            Query(_device, out dxgi);
            IDCompositionDevice* composition = null;
            fixed (Guid* id = &IDCompositionDevice.IID_Guid)
                PInvoke.DCompositionCreateDevice((IDXGIDevice*)dxgi, id, (void**)&composition).ThrowOnFailure();
            _composition = composition;
        }
        finally
        {
            Com.Release(ref dxgi);
        }

        IDCompositionTarget* target = null;
        IDCompositionVisual* visual = null;
        _composition->CreateTargetForHwnd(window, true, &target);
        _compositionTarget = target;
        _composition->CreateVisual(&visual);
        _visual = visual;
        _visual->SetContent((IUnknown*)_swapChain);
        _compositionTarget->SetRoot(_visual);
        _composition->Commit();
    }

    private void Capture(byte[] pixels)
    {
        var description = new D3D11_TEXTURE2D_DESC
        {
            Width = (uint)_width,
            Height = (uint)_height,
            MipLevels = 1,
            ArraySize = 1,
            Format = DXGI_FORMAT.DXGI_FORMAT_B8G8R8A8_UNORM,
            SampleDesc = new() { Count = 1 },
            Usage = D3D11_USAGE.D3D11_USAGE_STAGING,
            CPUAccessFlags = D3D11_CPU_ACCESS_FLAG.D3D11_CPU_ACCESS_READ
        };
        ID3D11Texture2D* copy = null;
        try
        {
            _device->CreateTexture2D(&description, null, &copy);
            _context->CopyResource((ID3D11Resource*)copy, (ID3D11Resource*)_backBuffer);
            D3D11_MAPPED_SUBRESOURCE map;
            _context->Map((ID3D11Resource*)copy, 0, D3D11_MAP.D3D11_MAP_READ, 0, &map);
            for (var y = 0; y < _height; y++)
                new ReadOnlySpan<byte>((byte*)map.pData + (long)y * map.RowPitch, _width * 4).CopyTo(pixels.AsSpan(y * _width * 4));
            _context->Unmap((ID3D11Resource*)copy, 0);
        }
        finally
        {
            Com.Release(ref copy);
        }
    }

    private static void Query<TFrom, TTo>(TFrom* from, out TTo* to) where TFrom : unmanaged where TTo : unmanaged, IComIID
    {
        TTo* result = null;
        fixed (Guid* id = &TTo.Guid) ((IUnknown*)from)->QueryInterface(id, (void**)&result).ThrowOnFailure();
        to = result;
    }
}
