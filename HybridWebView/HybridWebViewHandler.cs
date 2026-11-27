using Microsoft.Maui.Handlers;

namespace HybridWebView
{
    public partial class HybridWebViewHandler : WebViewHandler
    {
        public static IPropertyMapper<IWebView, IWebViewHandler> HybridWebViewMapper = new PropertyMapper<IWebView, IWebViewHandler>(WebViewHandler.Mapper)
        {
#if __ANDROID__
            [nameof(Android.Webkit.WebViewClient)] = MapHybridWebViewClient,
            [nameof(Android.Webkit.WebChromeClient)] = MapHybridWebChromeClient,
#endif
        };

        public HybridWebViewHandler() : base(HybridWebViewMapper, CommandMapper)
        {
        }

        public HybridWebViewHandler(IPropertyMapper? mapper = null, CommandMapper? commandMapper = null)
            : base(mapper ?? HybridWebViewMapper, commandMapper ?? CommandMapper)
        {
        }

#if ANDROID
        [Obsolete("Each Android handler now owns a fresh native WebView.")]
        public bool IsRestoringState => false;

        private AndroidHybridWebViewClient? _client;
        private HybridWebChromeClient? _chromeClient;
        internal bool RendererGone { get; set; }

        protected override Android.Webkit.WebView CreatePlatformView()
        {
            RendererGone = false;
            var view = base.CreatePlatformView();
            if (OperatingSystem.IsAndroidVersionAtLeast(23) && Context?.ApplicationInfo?.Flags.HasFlag(Android.Content.PM.ApplicationInfoFlags.HardwareAccelerated) == false)
                view.SetLayerType(Android.Views.LayerType.Software, null);
            return view;
        }

        public static void MapHybridWebViewClient(IWebViewHandler handler, IWebView webView)
        {
            if (handler is HybridWebViewHandler owner && !owner.RendererGone && owner._client == null &&
                ((IElementHandler)owner).PlatformView is Android.Webkit.WebView view)
            {
                owner._client = new AndroidHybridWebViewClient(owner);
                view.SetWebViewClient(owner._client);
            }
        }

        public static void MapHybridWebChromeClient(IWebViewHandler handler, IWebView webView)
        {
            if (handler is HybridWebViewHandler owner && !owner.RendererGone && owner._chromeClient == null &&
                ((IElementHandler)owner).PlatformView is Android.Webkit.WebView view)
            {
                owner._chromeClient = new HybridWebChromeClient(owner);
                view.SetWebChromeClient(owner._chromeClient);
            }
        }

        protected override void DisconnectHandler(Android.Webkit.WebView platformView)
        {
            _client = null;
            // MAUI only unregisters chrome callbacks during its API 26+ normal teardown.
            _chromeClient?.UnregisterCallbacks();
            _chromeClient = null;
            if (RendererGone)
            {
                // MAUI's ordinary teardown calls StopLoading, which requires a live renderer.
                (platformView.Parent as Android.Views.ViewGroup)?.RemoveView(platformView);
                platformView.Destroy();
                return;
            }

            platformView.RemoveJavascriptInterface("hybridWebViewHost");
            base.DisconnectHandler(platformView);
        }
#endif
    }
}
