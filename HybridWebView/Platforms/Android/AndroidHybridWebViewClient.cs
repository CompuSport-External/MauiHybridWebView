using Microsoft.Maui.Handlers;
using Android.Webkit;
using Microsoft.Maui.Platform;
using AWebView = Android.Webkit.WebView;

namespace HybridWebView
{
    public class AndroidHybridWebViewClient : MauiWebViewClient
    {
        private readonly WeakReference<HybridWebViewHandler> _handlerRef;

        public AndroidHybridWebViewClient(HybridWebViewHandler handler) : base(handler)
        {
            _handlerRef = new WeakReference<HybridWebViewHandler>(handler);
        }


        private bool TryGetAttachedHandler(AWebView? view, out HybridWebViewHandler handler)
        {
            if (view != null && _handlerRef.TryGetTarget(out var owner) && !owner.RendererGone &&
                ReferenceEquals(((IElementHandler)owner).PlatformView, view) &&
                ((IElementHandler)owner).VirtualView is HybridWebView web && ReferenceEquals(web.Handler, owner))
            {
                handler = owner;
                return true;
            }

            handler = null!;
            return false;
        }

        public override bool ShouldOverrideUrlLoading(AWebView? view, IWebResourceRequest? request) =>
            !TryGetAttachedHandler(view, out _) || base.ShouldOverrideUrlLoading(view, request);

        public override bool ShouldOverrideUrlLoading(AWebView? view, string? url) =>
            !TryGetAttachedHandler(view, out _) || base.ShouldOverrideUrlLoading(view, url);

        public override void OnPageStarted(AWebView? view, string? url, Android.Graphics.Bitmap? favicon)
        {
            if (url != "about:blank" && TryGetAttachedHandler(view, out _))
                base.OnPageStarted(view, url, favicon);
        }

        public override void OnPageFinished(AWebView? view, string? url)
        {
            if (url != "about:blank" && TryGetAttachedHandler(view, out _))
                base.OnPageFinished(view, url);
        }

        public override bool OnRenderProcessGone(AWebView? view, RenderProcessGoneDetail? detail)
        {
            if (view == null || !_handlerRef.TryGetTarget(out var owner) || owner.RendererGone ||
                !ReferenceEquals(((IElementHandler)owner).PlatformView, view))
                return true;

            bool notify = TryGetAttachedHandler(view, out _);
            owner.RendererGone = true;
            try
            {
                // Raise MAUI's ProcessTerminated event while subscribers still know which view failed.
                if (notify)
                    base.OnRenderProcessGone(view, detail);
            }
            finally
            {
                var handler = (IElementHandler)owner;
                if (ReferenceEquals(handler.PlatformView, view))
                    handler.DisconnectHandler();
            }
            return true;
        }

        public override void OnReceivedError(AWebView? view, IWebResourceRequest? request, WebResourceError? error)
        {
            if (TryGetAttachedHandler(view, out _))
                base.OnReceivedError(view, request, error);
        }

        public override void OnReceivedError(AWebView? view, ClientError errorCode, string? description, string? failingUrl)
        {
            if (TryGetAttachedHandler(view, out _))
                base.OnReceivedError(view, errorCode, description, failingUrl);
        }

        public override WebResourceResponse? ShouldInterceptRequest(AWebView? view, IWebResourceRequest? request)
        {
            if (!TryGetAttachedHandler(view, out _)) return null;
            if (request?.Url == null || !request.IsForMainFrame)
                return base.ShouldInterceptRequest(view, request);

            try
            {
                var cookieManager = Android.Webkit.CookieManager.Instance;

                if (cookieManager == null)
                    return base.ShouldInterceptRequest(view, request);

                foreach (var item in HybridWebView.AllRequestsCookies)
                {
                    var val = $"{item.Key}={item.Value}";
                    cookieManager.SetCookie("/", val);
                }

                return base.ShouldInterceptRequest(view, request);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("HybridWebView Error getting cookie manager or webview. " + ex.ToString());
                return base.ShouldInterceptRequest(view, request);
            }
        }

        private protected static IDictionary<string, string> GetHeaders(string contentType) =>
            new Dictionary<string, string> {
                { "Content-Type", contentType },
            };

    }

    public class HybridWebChromeClient : MauiWebChromeClient
    {
        public HybridWebChromeClient(IWebViewHandler handler) : base(handler)
        {

        }
    }
}
