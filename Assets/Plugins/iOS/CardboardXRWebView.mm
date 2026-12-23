// Web pages as textures, for windows in the scene. Each web window is a real WKWebView kept in the
// app's window behind Unity's view, where it runs as if visible but is never seen, and is snapshotted
// into a pixel buffer that the C# side (WebView.cs) copies into a texture. Clicks and scrolling come
// from C# as JavaScript, since nothing can touch the view.
//
// Video: WebKit draws <video> outside the page's own layers, so a snapshot shows it black. The user
// script below draws each playing video into a canvas laid over it, which a snapshot does show. The
// sound needs nothing: the web view plays it itself.
//
// Written to compile with or without ARC: no weak references, no retain or release. A web window is
// kept in a table until it's destroyed; its pixel buffer is freed there.

#import <Foundation/Foundation.h>
#import <UIKit/UIKit.h>
#import <WebKit/WebKit.h>
#import <AVFoundation/AVFoundation.h>
#include <stdlib.h>
#include <string.h>

static NSString* const kCXRVideoScript =
    @"(function(){"
     "if(window.__cxr)return;window.__cxr=1;"
     "function attach(v){"
     "if(v.__cxr)return;v.__cxr=1;"
     "var c=document.createElement('canvas');"
     "c.style.pointerEvents='none';"
     "var x=c.getContext('2d');"
     "function fit(){"
     "var w=v.videoWidth,h=v.videoHeight;if(!w||!h)return false;"
     "var s=Math.min(1,960/w);w=Math.round(w*s);h=Math.round(h*s);"
     "if(c.width!=w||c.height!=h){c.width=w;c.height=h;}"
     "var t=c.style;"
     "if(window.__cxrFull&&window.__cxrMain===v){"
     "if(c.parentNode!==document.body)document.body.appendChild(c);"
     "t.position='fixed';t.left='0';t.top='0';t.width='100vw';t.height='100vh';"
     "t.zIndex='2147483647';t.background='#000';t.objectFit='contain';"
     "return true;}"
     "if(!v.parentNode)return false;"
     "if(c.parentNode!==v.parentNode)v.parentNode.insertBefore(c,v.nextSibling);"
     "t.position='absolute';t.zIndex='1';t.background='';t.objectFit='fill';"
     "t.left=v.offsetLeft+'px';t.top=v.offsetTop+'px';"
     "t.width=v.offsetWidth+'px';t.height=v.offsetHeight+'px';"
     "return true;}"
     "function paint(){try{if(v.readyState>=2&&fit())x.drawImage(v,0,0,c.width,c.height);}catch(e){}}"
     "function loop(){paint();"
     "if(v.requestVideoFrameCallback)v.requestVideoFrameCallback(loop);else requestAnimationFrame(loop);}"
     "v.__cxrPaint=paint;"
     "loop();"
     "}"
     "window.__cxrScan=function(){var l=document.getElementsByTagName('video');"
     "for(var i=0;i<l.length;i++){attach(l[i]);if(l[i].__cxrPaint)l[i].__cxrPaint();}};"
     "window.__cxrScan();setInterval(window.__cxrScan,500);"
     "})();";

@interface CXRWebWindow : NSObject <WKNavigationDelegate, WKUIDelegate>
@property (nonatomic, strong) WKWebView* webView;
@property (nonatomic, assign) int width;
@property (nonatomic, assign) int height;
@property (nonatomic, assign) uint8_t* pixels;
@property (nonatomic, assign) CGContextRef context;
@property (nonatomic, assign) int frame;
@property (nonatomic, assign) BOOL busy;
@end

@implementation CXRWebWindow

- (void)capture
{
    if (self.busy || self.webView == nil || self.context == NULL)
        return;
    self.busy = YES;
    WKSnapshotConfiguration* configuration = [[WKSnapshotConfiguration alloc] init];
    // In points; the image comes at the screen's scale, so this makes it about the buffer's width.
    CGFloat scale = [UIScreen mainScreen].scale;
    configuration.snapshotWidth = @(self.width / (scale > 0 ? scale : 1));
    configuration.afterScreenUpdates = NO;
    CXRWebWindow* window = self;
    [self.webView takeSnapshotWithConfiguration:configuration completionHandler:^(UIImage* image, NSError* error) {
        if (image != nil && image.CGImage != NULL && window.context != NULL)
        {
            CGContextDrawImage(window.context, CGRectMake(0, 0, window.width, window.height), image.CGImage);
            window.frame = window.frame + 1;
        }
        window.busy = NO;
    }];
}

// Links that ask for a new window open in this one.
- (WKWebView*)webView:(WKWebView*)webView createWebViewWithConfiguration:(WKWebViewConfiguration*)configuration
    forNavigationAction:(WKNavigationAction*)navigationAction windowFeatures:(WKWindowFeatures*)windowFeatures
{
    if (navigationAction.targetFrame == nil)
        [webView loadRequest:navigationAction.request];
    return nil;
}

// Only web addresses: a link into another app would take the user out of the headset view. The
// policy one past Allow keeps web links in the web view when an installed app claims them.
- (void)webView:(WKWebView*)webView decidePolicyForNavigationAction:(WKNavigationAction*)navigationAction
    decisionHandler:(void (^)(WKNavigationActionPolicy))decisionHandler
{
    NSString* scheme = navigationAction.request.URL.scheme.lowercaseString;
    if ([scheme isEqualToString:@"http"] || [scheme isEqualToString:@"https"])
        decisionHandler((WKNavigationActionPolicy)(WKNavigationActionPolicyAllow + 2));
    else if ([scheme isEqualToString:@"about"] || [scheme isEqualToString:@"blob"] || [scheme isEqualToString:@"data"])
        decisionHandler(WKNavigationActionPolicyAllow);
    else
        decisionHandler(WKNavigationActionPolicyCancel);
}

@end

static NSMutableDictionary<NSNumber*, CXRWebWindow*>* sCXRWindows = nil;
static int sCXRNextHandle = 1;

static CXRWebWindow* CXRWindow(int handle)
{
    return sCXRWindows != nil ? sCXRWindows[@(handle)] : nil;
}

static UIWindow* CXRAppWindow(void)
{
    UIApplication* application = [UIApplication sharedApplication];
    for (UIScene* scene in application.connectedScenes)
    {
        if (![scene isKindOfClass:[UIWindowScene class]])
            continue;
        UIWindowScene* windowScene = (UIWindowScene*)scene;
        for (UIWindow* window in windowScene.windows)
        {
            if (window.isKeyWindow)
                return window;
        }
        if (windowScene.windows.count > 0)
            return windowScene.windows.firstObject;
    }
    id<UIApplicationDelegate> delegate = application.delegate;
    if ([delegate respondsToSelector:@selector(window)])
        return delegate.window;
    return nil;
}

static const char* CXRCopy(NSString* text)
{
    const char* utf8 = text != nil ? text.UTF8String : "";
    return strdup(utf8 != NULL ? utf8 : "");
}

// A web window whose page is pageWidth by pageHeight points, snapshotted into a buffer width by
// height pixels (RGBA, top row first). Returns its handle, or 0.
extern "C" int CXRWeb_Create(int width, int height, int pageWidth, int pageHeight)
{
    if (width <= 0 || height <= 0 || pageWidth <= 0 || pageHeight <= 0)
        return 0;
    UIWindow* appWindow = CXRAppWindow();
    if (appWindow == nil)
        return 0;

    // Sound even with the phone's silent switch on, as a video app has.
    [[AVAudioSession sharedInstance] setCategory:AVAudioSessionCategoryPlayback error:nil];

    WKWebViewConfiguration* configuration = [[WKWebViewConfiguration alloc] init];
    configuration.allowsInlineMediaPlayback = YES;
    configuration.mediaTypesRequiringUserActionForPlayback = WKAudiovisualMediaTypeNone;
    configuration.allowsPictureInPictureMediaPlayback = NO;
    WKUserScript* script = [[WKUserScript alloc] initWithSource:kCXRVideoScript
        injectionTime:WKUserScriptInjectionTimeAtDocumentEnd forMainFrameOnly:NO];
    [configuration.userContentController addUserScript:script];

    CXRWebWindow* window = [[CXRWebWindow alloc] init];
    window.width = width;
    window.height = height;
    window.pixels = (uint8_t*)calloc((size_t)width * (size_t)height, 4);
    if (window.pixels == NULL)
        return 0;
    CGColorSpaceRef colorSpace = CGColorSpaceCreateDeviceRGB();
    window.context = CGBitmapContextCreate(window.pixels, width, height, 8, (size_t)width * 4, colorSpace,
        (CGBitmapInfo)kCGImageAlphaPremultipliedLast | kCGBitmapByteOrder32Big);
    CGColorSpaceRelease(colorSpace);
    if (window.context == NULL)
    {
        free(window.pixels);
        window.pixels = NULL;
        return 0;
    }
    CGContextSetInterpolationQuality(window.context, kCGInterpolationLow);

    WKWebView* view = [[WKWebView alloc] initWithFrame:CGRectMake(0, 0, pageWidth, pageHeight) configuration:configuration];
    // A desktop browser's name, so sites send pages that work with a pointer rather than touches.
    view.customUserAgent = @"Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.0 Safari/605.1.15";
    view.opaque = YES;
    view.backgroundColor = [UIColor blackColor];
    view.userInteractionEnabled = NO;
    view.scrollView.bounces = NO;
    view.scrollView.contentInsetAdjustmentBehavior = UIScrollViewContentInsetAdjustmentNever;
    view.navigationDelegate = window;
    view.UIDelegate = window;
    window.webView = view;
    // Behind everything, Unity's view included.
    [appWindow insertSubview:view atIndex:0];

    if (sCXRWindows == nil)
        sCXRWindows = [[NSMutableDictionary alloc] init];
    int handle = sCXRNextHandle++;
    sCXRWindows[@(handle)] = window;
    return handle;
}

extern "C" void CXRWeb_Destroy(int handle)
{
    CXRWebWindow* window = CXRWindow(handle);
    if (window == nil)
        return;
    [window.webView stopLoading];
    [window.webView loadHTMLString:@"" baseURL:nil];
    window.webView.navigationDelegate = nil;
    window.webView.UIDelegate = nil;
    [window.webView removeFromSuperview];
    window.webView = nil;
    if (window.context != NULL)
    {
        CGContextRelease(window.context);
        window.context = NULL;
    }
    // A snapshot still on its way checks the context, which is gone, so the buffer can go too.
    if (window.pixels != NULL)
    {
        free(window.pixels);
        window.pixels = NULL;
    }
    [sCXRWindows removeObjectForKey:@(handle)];
}

extern "C" void CXRWeb_Load(int handle, const char* url)
{
    CXRWebWindow* window = CXRWindow(handle);
    if (window == nil || url == NULL)
        return;
    NSURL* address = [NSURL URLWithString:[NSString stringWithUTF8String:url]];
    if (address != nil)
        [window.webView loadRequest:[NSURLRequest requestWithURL:address]];
}

extern "C" void CXRWeb_LoadHtml(int handle, const char* html)
{
    CXRWebWindow* window = CXRWindow(handle);
    if (window == nil || html == NULL)
        return;
    [window.webView loadHTMLString:[NSString stringWithUTF8String:html] baseURL:nil];
}

// Starts a snapshot unless one is under way, and returns how many have been taken: when that
// changes, the buffer holds a new picture.
extern "C" int CXRWeb_Tick(int handle)
{
    CXRWebWindow* window = CXRWindow(handle);
    if (window == nil)
        return 0;
    [window capture];
    return window.frame;
}

extern "C" const void* CXRWeb_Pixels(int handle)
{
    CXRWebWindow* window = CXRWindow(handle);
    return window != nil ? window.pixels : NULL;
}

extern "C" void CXRWeb_Eval(int handle, const char* script)
{
    CXRWebWindow* window = CXRWindow(handle);
    if (window == nil || script == NULL)
        return;
    [window.webView evaluateJavaScript:[NSString stringWithUTF8String:script] completionHandler:nil];
}

extern "C" void CXRWeb_Back(int handle)
{
    CXRWebWindow* window = CXRWindow(handle);
    if (window != nil && window.webView.canGoBack)
        [window.webView goBack];
}

extern "C" void CXRWeb_Forward(int handle)
{
    CXRWebWindow* window = CXRWindow(handle);
    if (window != nil && window.webView.canGoForward)
        [window.webView goForward];
}

extern "C" void CXRWeb_Reload(int handle)
{
    CXRWebWindow* window = CXRWindow(handle);
    if (window != nil)
        [window.webView reload];
}

extern "C" int CXRWeb_IsLoading(int handle)
{
    CXRWebWindow* window = CXRWindow(handle);
    return window != nil && window.webView.isLoading ? 1 : 0;
}

// The caller frees these.
extern "C" const char* CXRWeb_Url(int handle)
{
    CXRWebWindow* window = CXRWindow(handle);
    return CXRCopy(window != nil ? window.webView.URL.absoluteString : nil);
}

extern "C" const char* CXRWeb_Title(int handle)
{
    CXRWebWindow* window = CXRWindow(handle);
    return CXRCopy(window != nil ? window.webView.title : nil);
}
