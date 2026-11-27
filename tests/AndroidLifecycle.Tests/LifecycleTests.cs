using Microsoft.Maui.Platform;
using Xunit;

namespace HybridWebView.Tests;

public class LifecycleTests
{
    [Fact]
    public void RemappingAnAttachedWebViewPreservesTheNavigatedPage()
    {
        const string start = "https://example.test/start";
        const string scorecard = "https://example.test/scorecard/42";
        var web = new HybridWebView { StartPath = start };
        var initialized = new List<object>();
        web.HybridWebViewInitialized += (_, e) => initialized.Add(e.WebView);
        var handler = new HybridWebViewHandler();
        var native = handler.Attach(web);
        web.Navigate(scorecard);

        // CSNativeApp sets StartPath and leaves Source unset. Mapping the retained
        // handler again must neither restart the app nor reload its current URL.
        handler.ApplyMappings(web);

        Assert.Equal(new[] { start, scorecard }, web.Loads);
        Assert.Null(web.Source);
        Assert.Same(handler, web.Handler);
        Assert.Same(native, handler.PlatformView);
        Assert.Same(native, Assert.Single(initialized));
        Assert.Equal(0, native.TimesDestroyed);
    }

    [Fact]
    public void CurrentClientAllowsLinkNavigationAfterRemappingAndRetiredClientIgnoresIt()
    {
        const string link = "https://example.test/results";
        var request = new LinkRequest(new Uri(link));
        var web = new HybridWebView { StartPath = "https://example.test/start" };
        var handler = new HybridWebViewHandler();
        var native = handler.Attach(web);
        handler.ApplyMappings(web);

        var client = Assert.IsType<AndroidHybridWebViewClient>(native.Client);
        Assert.False(client.ShouldOverrideUrlLoading(native, request));
        client.OnPageStarted(native, link, null);
        client.OnPageFinished(native, link);

        handler.DisconnectHandler();
        Assert.True(client.ShouldOverrideUrlLoading(native, request));
        client.OnPageStarted(native, link, null);
        client.OnPageFinished(native, link);
        Assert.Equal(new[] { link }, client.Started);
        Assert.Equal(new[] { link }, client.Finished);
    }

    private sealed record LinkRequest(Uri Url) : Android.Webkit.IWebResourceRequest
    {
        public bool IsForMainFrame => true;
    }

    [Fact]
    public void RepeatedMappingKeepsBothClientsAndBoundSource()
    {
        var web = new HybridWebView { Source = new object() };
        var source = web.Source;
        var handler = new HybridWebViewHandler();
        var native = handler.Attach(web);
        var client = Assert.IsType<AndroidHybridWebViewClient>(native.Client);
        var chrome = Assert.IsType<HybridWebChromeClient>(native.Chrome);

        HybridWebViewHandler.MapHybridWebViewClient(handler, web);
        HybridWebViewHandler.MapHybridWebChromeClient(handler, web);
        Assert.Same(client, native.Client);
        Assert.Same(chrome, native.Chrome);

        handler.DisconnectHandler();
        HybridWebViewHandler.MapHybridWebViewClient(handler, web);
        new HybridWebViewHandler().Attach(web);
        Assert.Same(source, web.Source);
        Assert.Empty(web.Loads);
    }

    [Fact]
    public void FirstRealNavigationAfterReattachmentIsDelivered()
    {
        var web = new HybridWebView { StartPath = "https://example.test/start" };
        var old = new HybridWebViewHandler();
        var first = old.Attach(web);
        var retired = Assert.IsAssignableFrom<MauiWebViewClient>(first.Client);
        old.DisconnectHandler();

        var next = new HybridWebViewHandler().Attach(web);
        Assert.NotSame(first, next);
        Assert.Equal(1, first.TimesDestroyed);
        Assert.Equal(new[] { web.StartPath, web.StartPath }, web.Loads);

        var client = Assert.IsAssignableFrom<MauiWebViewClient>(next.Client);
        client.OnPageStarted(next, "about:blank", null);
        client.OnPageFinished(next, "about:blank");
        const string url = "https://example.test/events";
        client.OnPageStarted(next, url, null);
        client.OnPageFinished(next, url);
        retired.OnPageStarted(first, url, null);
        retired.OnPageFinished(first, url);
        Assert.Equal(new[] { url }, client.Started);
        Assert.Equal(new[] { url }, client.Finished);
        Assert.Empty(retired.Started);
        Assert.Empty(retired.Finished);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RendererExitRetiresOnlyItsOwnNativeView(bool replaceInEvent)
    {
        var web = new HybridWebView();
        var handler = new HybridWebViewHandler();
        var dead = handler.Attach(web);
        dead.Parent = new Android.Views.ViewGroup();
        int notifications = 0;
        web.ProcessTerminated = () =>
        {
            notifications++;
            if (!replaceInEvent) return;
            handler.DisconnectHandler();
            new HybridWebViewHandler().Attach(web);
        };
        Assert.True(dead.Client!.OnRenderProcessGone(dead, new()));
        Assert.True(dead.Client.OnRenderProcessGone(dead, new()));
        Assert.Equal(1, notifications);
        Assert.Null(dead.Parent);
        Assert.Equal(1, dead.TimesDestroyed);
        if (replaceInEvent)
        {
            Assert.NotNull(web.Handler?.PlatformView);
            Assert.NotSame(dead, web.Handler.PlatformView);
        }
        else Assert.Null(web.Handler);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DelayedInitializationCannotPublishForARetiredHandler(bool replace)
    {
        var gate = new TaskCompletionSource();
        var web = new HybridWebView { Initialization = gate.Task };
        var first = new HybridWebViewHandler();
        var initialized = new List<object>();
        web.HybridWebViewInitialized += (_, e) => initialized.Add(e.WebView);

        // Complete the await inline so the assertions observe the old continuation.
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        try
        {
            first.Attach(web);
            first.DisconnectHandler();
            web.Initialization = Task.CompletedTask;
            if (replace) new HybridWebViewHandler().Attach(web);
            gate.SetResult();
            if (replace) Assert.Same(web.Handler!.PlatformView, Assert.Single(initialized));
            else Assert.Empty(initialized);
            Assert.Equal(replace ? 1 : 0, web.Loads.Count);
        }
        finally { SynchronizationContext.SetSynchronizationContext(previous); }
    }
}
