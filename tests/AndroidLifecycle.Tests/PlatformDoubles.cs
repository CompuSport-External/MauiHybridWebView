// Host-side substitutes for the Android runtime and MAUI handler plumbing.
global using Microsoft.Maui;
global using Microsoft.Maui.Controls;
using Microsoft.Maui.Handlers;
using NativeView = Android.Webkit.WebView;

namespace Microsoft.Maui
{
    public interface IWebView { }
    public interface IElementHandler
    {
        object? PlatformView { get; }
        object? VirtualView { get; }
        void DisconnectHandler();
    }
    public interface IPropertyMapper { }
    public interface IPropertyMapper<T, H> : IPropertyMapper { }
    public class PropertyMapper<T, H> : Dictionary<string, Action<H, T>>, IPropertyMapper<T, H>
    {
        public PropertyMapper(IPropertyMapper parent) { }
    }
    public class CommandMapper { }
}
namespace Microsoft.Maui.Controls
{
    public class WebView : IWebView
    {
        public IWebViewHandler? Handler { get; internal set; }
        public object? Source { get; set; }
        protected virtual void OnHandlerChanged() { }
        internal void NotifyHandlerChanged() => OnHandlerChanged();
        public Task<string> EvaluateJavaScriptAsync(string script) => throw new NotSupportedException();
    }
}
namespace Microsoft.Maui.Handlers
{
    public interface IWebViewHandler : IElementHandler { }
    public class WebViewHandler : IWebViewHandler
    {
        private readonly IPropertyMapper _mapper;
        public WebViewHandler(IPropertyMapper mapper, CommandMapper commands) => _mapper = mapper;
        private sealed class EmptyMapper : IPropertyMapper { }
        public static IPropertyMapper Mapper { get; } = new EmptyMapper();
        public static CommandMapper CommandMapper { get; } = new();
        public Android.Content.PM.Context? Context => null;
        public object? PlatformView { get; private set; }
        public object? VirtualView { get; private set; }
        protected virtual NativeView CreatePlatformView() => new();
        protected virtual void DisconnectHandler(NativeView view) => view.Destroy();
        public NativeView Attach(WebView view)
        {
            var native = CreatePlatformView();
            PlatformView = native;
            VirtualView = view;
            view.Handler = this;
            ApplyMappings(view);
            view.NotifyHandlerChanged();
            return native;
        }
        public void ApplyMappings(WebView view)
        {
            foreach (var map in ((PropertyMapper<IWebView, IWebViewHandler>)_mapper).Values)
                map(this, view);
        }
        public void DisconnectHandler()
        {
            if (PlatformView is not NativeView native) return;
            PlatformView = null;
            DisconnectHandler(native);
            if (VirtualView is WebView view && view.Handler == this)
            {
                view.Handler = null;
                view.NotifyHandlerChanged();
            }
            VirtualView = null;
        }
    }
}
namespace Android.Content.PM
{
    public enum ApplicationInfoFlags { HardwareAccelerated = 1 }
    public record ApplicationInfo(ApplicationInfoFlags Flags);
    public record Context(ApplicationInfo ApplicationInfo);
}
namespace Android.Views
{
    public enum LayerType { Software }
    public class ViewGroup { public void RemoveView(NativeView view) => view.Parent = null; }
}
namespace Android.Graphics { public class Bitmap { } }
namespace Android.Webkit
{
    public class WebView
    {
        public Views.ViewGroup? Parent { get; set; }
        public WebViewClient? Client { get; private set; }
        public WebChromeClient? Chrome { get; private set; }
        public int TimesDestroyed { get; private set; }
        public void SetLayerType(Views.LayerType type, object? paint) { }
        public void SetWebViewClient(WebViewClient client) => Client = client;
        public void SetWebChromeClient(WebChromeClient client) => Chrome = client;
        public void RemoveJavascriptInterface(string name) { }
        public void Destroy() => TimesDestroyed++;
    }
    public class RenderProcessGoneDetail { }
    public class WebResourceError { }
    public class WebResourceResponse { }
    public enum ClientError { }
    public interface IWebResourceRequest { Uri? Url { get; } bool IsForMainFrame { get; } }
    public class CookieManager
    {
        public static CookieManager? Instance => null;
        public void SetCookie(string url, string value) { }
    }
    public class WebChromeClient { }
    public class WebViewClient
    {
        public virtual bool ShouldOverrideUrlLoading(WebView? view, IWebResourceRequest? request) => false;
        public virtual bool ShouldOverrideUrlLoading(WebView? view, string? url) => false;
        public virtual void OnPageStarted(WebView? view, string? url, Graphics.Bitmap? favicon) { }
        public virtual void OnPageFinished(WebView? view, string? url) { }
        public virtual bool OnRenderProcessGone(WebView? view, RenderProcessGoneDetail? detail) => false;
        public virtual void OnReceivedError(WebView? view, IWebResourceRequest? request, WebResourceError? error) { }
        public virtual void OnReceivedError(WebView? view, ClientError code, string? description, string? url) { }
        public virtual WebResourceResponse? ShouldInterceptRequest(WebView? view, IWebResourceRequest? request) => null;
    }
}
namespace Microsoft.Maui.Platform
{
    using Android.Webkit;
    public class MauiWebChromeClient : WebChromeClient
    {
        public MauiWebChromeClient(IWebViewHandler handler) { }
        public void UnregisterCallbacks() { }
    }
    public class MauiWebViewClient(WebViewHandler handler) : WebViewClient
    {
        public List<string?> Started { get; } = [];
        public List<string?> Finished { get; } = [];
        public override void OnPageStarted(NativeView? view, string? url, Android.Graphics.Bitmap? favicon) => Started.Add(url);
        public override void OnPageFinished(NativeView? view, string? url) => Finished.Add(url);
        public override bool OnRenderProcessGone(NativeView? view, RenderProcessGoneDetail? detail)
        {
            ((global::HybridWebView.HybridWebView)handler.VirtualView!).ProcessTerminated?.Invoke();
            return false;
        }
    }
}
namespace HybridWebView
{
    public partial class HybridWebView
    {
        internal Action? ProcessTerminated;
        internal Task Initialization { get; set; } = Task.CompletedTask;
        internal List<string> Loads { get; } = [];
        private NativeView PlatformWebView => (NativeView)Handler!.PlatformView!;
        private partial Task InitializeHybridWebView() => Initialization;
        private partial void NavigateCore(string url) => Loads.Add(url);
        public partial Task ClearCacheAsync() => Task.CompletedTask;
        public partial Task ClearAllCookiesAsync() => Task.CompletedTask;
    }
}
