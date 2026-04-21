using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Dalamud.Interface.ImGuiNotification;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Plugin.Services;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace XIVRolladeck.Systems;

public sealed class StreamCapture : IDisposable
{
    [DllImport("user32.dll")]
    private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);
    private const uint PW_RENDERFULLCONTENT = 0x00000002;

    // Persistent profile folder — session (Twitch login) survives across game sessions.
    private static readonly string ProfileFolder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "XIV Rolladeck", "BrowserProfile");

    // Hidden from Alt+Tab via WS_EX_TOOLWINDOW, but we keep Sizable border
    // so it looks normal when temporarily shown for login.
    private sealed class BrowserForm : Form
    {
        protected override CreateParams CreateParams
        {
            get
            {
                var cp     = base.CreateParams;
                cp.ExStyle |= 0x80; // WS_EX_TOOLWINDOW — keeps it off taskbar/Alt+Tab
                return cp;
            }
        }
    }

    private BrowserForm? _hiddenForm;
    private WebView2?    _webView;
    private IntPtr       _hwnd;

    private Thread? _staThread;
    private Thread? _captureThread;

    private volatile bool    _running;
    private volatile bool    _disposed;
    private volatile byte[]? _pendingBytes;

    private int     _captureW        = 1280;
    private int     _captureH        = 720;
    private string  _currentStreamUrl = "";
    private bool    _inLoginMode;

    private IDalamudTextureWrap? _currentTexture;

    public string DjName         { get; private set; } = "";
    public string TwitchUsername  { get; private set; } = "";
    public bool   IsReady         { get; private set; }
    public bool   IsInLoginMode   => _inLoginMode;

    public IDalamudTextureWrap? CurrentTexture => _currentTexture;

    public StreamCapture()
    {
        Directory.CreateDirectory(ProfileFolder);

        _staThread = new Thread(RunSTA)
        {
            IsBackground = true,
            Name         = "RolladeckBrowserSTA"
        };
        _staThread.SetApartmentState(ApartmentState.STA);
        _staThread.Start();
    }

    public void Navigate(string url, string djName, string twitchUsername)
    {
        DjName            = djName;
        TwitchUsername    = twitchUsername;
        _currentStreamUrl = url;
        _hiddenForm?.BeginInvoke(() => _webView?.CoreWebView2?.Navigate(url));
    }

    public void SetMuted(bool muted)
    {
        var script = muted ? "window.rdkSetMuted(true)" : "window.rdkSetMuted(false)";
        _hiddenForm?.BeginInvoke(() => _webView?.CoreWebView2?.ExecuteScriptAsync(script));
    }

    public void SetVolume(float volume)
    {
        var v = Math.Clamp(volume, 0f, 1f).ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
        _hiddenForm?.BeginInvoke(() => _webView?.CoreWebView2?.ExecuteScriptAsync($"window.rdkSetVolume({v})"));
    }

    // Shows the hidden browser on-screen so the user can log into Twitch.
    // When login is detected, the form hides itself and resumes the stream.
    public void BeginTwitchLogin()
    {
        if (_hiddenForm == null || _inLoginMode) return;
        _hiddenForm.BeginInvoke(() =>
        {
            _inLoginMode = true;

            // Bring the form on-screen as a normal-looking window.
            _hiddenForm.FormBorderStyle = FormBorderStyle.Sizable;
            _hiddenForm.Text            = "XIV Rolladeck — Connect Twitch";
            _hiddenForm.ShowInTaskbar   = true;
            _hiddenForm.TopMost         = true;
            _hiddenForm.Size            = new Size(520, 720);
            _hiddenForm.Location        = new Point(200, 100);

            _webView!.CoreWebView2.NavigationCompleted += OnLoginNavigationCompleted;
            _webView!.CoreWebView2.Navigate("https://www.twitch.tv/login");
        });
    }

    private void OnLoginNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        var url = _webView?.Source?.ToString() ?? "";

        // Stay in login mode while on Twitch's auth pages.
        if (url.Contains("/login")    || url.Contains("/passport") ||
            url.Contains("id.twitch") || !url.Contains("twitch.tv"))
            return;

        // Navigated to a non-login Twitch URL — login is complete.
        _webView!.CoreWebView2.NavigationCompleted -= OnLoginNavigationCompleted;
        _inLoginMode = false;

        // Hide the form off-screen again and resume the stream.
        _hiddenForm!.ShowInTaskbar   = false;
        _hiddenForm!.TopMost         = false;
        _hiddenForm!.FormBorderStyle = FormBorderStyle.None;
        _hiddenForm!.Size            = new Size(_captureW, _captureH);
        _hiddenForm!.Location        = new Point(-99999, 0);

        if (!string.IsNullOrEmpty(_currentStreamUrl))
            _webView!.CoreWebView2.Navigate(_currentStreamUrl);
    }

    // Called on the Framework/game thread — safe to create GPU textures here.
    public void OnFrameworkTick(IFramework _)
    {
        if (_disposed || _inLoginMode) return;

        var bytes = Interlocked.Exchange(ref _pendingBytes, null);
        if (bytes == null) return;

        try
        {
            var spec   = RawImageSpecification.Bgra32(_captureW, _captureH);
            var newTex = Plugin.Textures.CreateFromRaw(spec, bytes);
            var old    = _currentTexture;
            _currentTexture = newTex;
            old?.Dispose();
        }
        catch (Exception ex)
        {
            Plugin.Log.Warning($"[StreamCapture] Texture upload failed: {ex.Message}");
        }
    }

    public void UpdateSize(int width, int height)
    {
        if (_captureW == width && _captureH == height) return;
        _captureW = width;
        _captureH = height;
        _hiddenForm?.BeginInvoke(() =>
        {
            if (_hiddenForm is null || _inLoginMode) return;
            _hiddenForm.Width  = width;
            _hiddenForm.Height = height;
        });
    }

    private void RunSTA()
    {
        Application.EnableVisualStyles();

        _hiddenForm = new BrowserForm
        {
            Width           = _captureW,
            Height          = _captureH,
            FormBorderStyle = FormBorderStyle.None,
            ShowInTaskbar   = false,
            Location        = new Point(-99999, 0)
        };

        _webView = new WebView2 { Dock = DockStyle.Fill };
        _hiddenForm.Controls.Add(_webView);

        _hiddenForm.Load += async (_, _) =>
        {
            try
            {
                var env = await CoreWebView2Environment.CreateAsync(null, ProfileFolder,
                    new CoreWebView2EnvironmentOptions
                    {
                        AdditionalBrowserArguments = "--autoplay-policy=no-user-gesture-required"
                    });
                await _webView.EnsureCoreWebView2Async(env);
                _hwnd    = _hiddenForm.Handle;
                IsReady  = true;
                _running = true;
                _captureThread = new Thread(CaptureLoop)
                {
                    IsBackground = true,
                    Name         = "RolladeckCapture"
                };
                _captureThread.Start();
            }
            catch (Exception ex)
            {
                Plugin.Log.Error($"[StreamCapture] WebView2 init failed: {ex.Message}");
                Plugin.DalamudNotifications.AddNotification(new Notification
                {
                    Title   = "XIV Rolladeck",
                    Content = "In-game player failed to start. Is the Edge WebView2 Runtime installed?",
                    Type    = NotificationType.Error
                });
            }
        };

        Application.Run(_hiddenForm);
    }

    private void CaptureLoop()
    {
        while (_running && !_disposed)
        {
            try
            {
                if (_hwnd != IntPtr.Zero && !_inLoginMode)
                {
                    using var bmp = new Bitmap(_captureW, _captureH, PixelFormat.Format32bppArgb);
                    using var g   = Graphics.FromImage(bmp);
                    var hdc = g.GetHdc();
                    PrintWindow(_hwnd, hdc, PW_RENDERFULLCONTENT);
                    g.ReleaseHdc(hdc);

                    var locked = bmp.LockBits(
                        new Rectangle(0, 0, _captureW, _captureH),
                        ImageLockMode.ReadOnly,
                        PixelFormat.Format32bppArgb);
                    var bytes = new byte[locked.Stride * locked.Height];
                    Marshal.Copy(locked.Scan0, bytes, 0, bytes.Length);
                    bmp.UnlockBits(locked);

                    Interlocked.Exchange(ref _pendingBytes, bytes);
                }
            }
            catch (Exception ex) when (!_disposed)
            {
                Plugin.Log.Warning($"[StreamCapture] Capture error: {ex.Message}");
            }

            Thread.Sleep(33); // ~30 fps
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _running  = false;

        _currentTexture?.Dispose();
        _currentTexture = null;

        try { _hiddenForm?.BeginInvoke(Application.ExitThread); }
        catch { /* form may already be gone */ }
    }
}
