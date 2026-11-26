using Android.Views;
using Android.Webkit;
using Java.Interop;
using AWebView = Android.Webkit.WebView;

namespace HybridWebView
{
    partial class HybridWebView
    {
        private AWebView PlatformWebView => (AWebView)Handler?.PlatformView!;


        private partial Task InitializeHybridWebView()
        {
            // Note that this is a per-app setting and not per-control, so if you enable
            // this, it is enabled for all Android WebViews in the app.
            AWebView.SetWebContentsDebuggingEnabled(enabled: true);

            if (PlatformWebView == null)
                return Task.CompletedTask;

            PlatformWebView.OverScrollMode = OverScrollMode.Never;
            //PlatformWebView.Settings.SetAppCacheEnabled(true);
            PlatformWebView.Settings.BuiltInZoomControls = true;
            PlatformWebView.Settings.DisplayZoomControls = false;
            //Fixe texte du bracket si zoomed out
            PlatformWebView.Settings.MinimumFontSize = 1;

            PlatformWebView.Settings.SetGeolocationEnabled(true);
            //e.Settings.SetGeolocationDatabasePath(e.Context.FilesDir.Path);

            //Fixe accessibility size increase
            PlatformWebView.Settings.TextZoom = 100;

            PlatformWebView.AddJavascriptInterface(new HybridWebViewJavaScriptInterface(this, PlatformWebView), "hybridWebViewHost");

            Android.Webkit.CookieManager.Instance?.SetAcceptCookie(true);
            Android.Webkit.CookieManager.Instance?.SetAcceptThirdPartyCookies(PlatformWebView, true);

            return Task.CompletedTask;
        }

        private partial void NavigateCore(string url)
        {
            var cookieManager = Android.Webkit.CookieManager.Instance;
            if (cookieManager != null)
            {
                foreach (var item in HybridWebView.AllRequestsCookies)
                {
                    var val = $"{item.Key}={item.Value}";
                    cookieManager.SetCookie("/", val);
                }
                cookieManager.Flush();
            }

            if (string.IsNullOrEmpty(url))
                return;

            if (Handler?.PlatformView is not AWebView platformWebView)
                return;

            platformWebView.LoadUrl(new Uri(url).ToString(), HybridWebView.AdditionalHeaders);
        }

        public partial Task ClearAllCookiesAsync()
        {
            var cookieManager = Android.Webkit.CookieManager.Instance;
            if (cookieManager == null)
                return Task.CompletedTask;

            // Ne pas faire car ca flush les cookies de antiforgery
            // cookieManager.RemoveAllCookies(null);

            foreach (var item in HybridWebView.AllRequestsCookies)
            {
                var val = $"{item.Key}={item.Value}";
                cookieManager.SetCookie("/", val);
            }

            cookieManager.RemoveSessionCookies(null); // Use RemoveSessionCookies instead of RemoveExpiredCookie
            cookieManager.Flush();

            if (Handler?.PlatformView is AWebView platformWebView)
                platformWebView.ClearCache(true);

            return Task.CompletedTask;
        }

        public partial Task ClearCacheAsync()
        {
            if (Handler?.PlatformView is AWebView platformWebView)
            {
                platformWebView.ClearCache(true);
            }

            return Task.CompletedTask;
        }

        private sealed class HybridWebViewJavaScriptInterface : Java.Lang.Object
        {
            private readonly WeakReference<HybridWebView> _webView;
            private readonly WeakReference<AWebView> _platformView;

            public HybridWebViewJavaScriptInterface(HybridWebView webView, AWebView platformView)
            {
                _webView = new(webView);
                _platformView = new(platformView);
            }

            [JavascriptInterface]
            [Export("sendMessage")]
            public void SendMessage(string message)
            {
                if (_webView.TryGetTarget(out var web) && _platformView.TryGetTarget(out var platformView) &&
                    web.Handler is IElementHandler handler && handler is not HybridWebViewHandler { RendererGone: true } &&
                    ReferenceEquals(handler.PlatformView, platformView))
                    web.OnMessageReceived(message);
            }
        }
    }
}
