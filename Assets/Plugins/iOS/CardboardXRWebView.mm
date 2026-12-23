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
#import <Speech/Speech.h>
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

// On an iPhone a video plays in the system's full-screen player, over everything, unless its element
// says playsinline, which desktop pages such as YouTube's don't. This runs before the page's own
// scripts: it marks every video inline, before it can play, and makes the ways into full screen do
// nothing.
static NSString* const kCXRInlineScript =
    @"(function(){"
     "if(window.__cxrInline)return;window.__cxrInline=1;"
     "function mark(v){try{v.setAttribute('playsinline','');v.setAttribute('webkit-playsinline','');v.playsInline=true;}catch(e){}}"
     "var M=HTMLMediaElement.prototype,play=M.play;"
     "M.play=function(){mark(this);return play.apply(this,arguments);};"
     "var V=HTMLVideoElement.prototype;"
     "V.webkitEnterFullscreen=function(){};V.webkitEnterFullScreen=function(){};"
     "try{Object.defineProperty(V,'webkitSupportsFullscreen',{get:function(){return false;}});}catch(e){}"
     "var E=Element.prototype,none=function(){return Promise.resolve();};"
     "E.requestFullscreen=none;E.webkitRequestFullscreen=none;E.webkitRequestFullScreen=none;"
     "var make=document.createElement;"
     "document.createElement=function(n){var e=make.apply(document,arguments);"
     "if(typeof n==='string'&&n.toLowerCase()==='video')mark(e);return e;};"
     "function all(){var l=document.getElementsByTagName('video');for(var i=0;i<l.length;i++)mark(l[i]);}"
     "try{new MutationObserver(all).observe(document.documentElement||document,{childList:true,subtree:true});}catch(e){}"
     "all();"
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

// A page that asks for the microphone or camera (voice search, say) gets it without a prompt inside
// the page: iOS still asks the user once for the app as a whole.
- (void)webView:(WKWebView*)webView requestMediaCapturePermissionForOrigin:(WKSecurityOrigin*)origin
    initiatedByFrame:(WKFrameInfo*)frame type:(WKMediaCaptureType)type
    decisionHandler:(void (^)(WKPermissionDecision))decisionHandler API_AVAILABLE(ios(15.0))
{
    decisionHandler(WKPermissionDecisionGrant);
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
    WKUserScript* inlineScript = [[WKUserScript alloc] initWithSource:kCXRInlineScript
        injectionTime:WKUserScriptInjectionTimeAtDocumentStart forMainFrameOnly:NO];
    [configuration.userContentController addUserScript:inlineScript];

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

// ---- Dictation: speech to text with the phone's own recognizer, for typing by voice. One at a time.
// State: 0 idle, 1 listening, 3 not allowed or failed. The text so far can be read at any time.

@interface CXRVoice : NSObject
@property (nonatomic, strong) SFSpeechRecognizer* recognizer;
@property (nonatomic, strong) AVAudioEngine* engine;
@property (nonatomic, strong) SFSpeechAudioBufferRecognitionRequest* request;
@property (nonatomic, strong) SFSpeechRecognitionTask* task;
@property (nonatomic, copy) NSString* text;
@property (nonatomic, assign) int state;
@property (nonatomic, assign) int session;
@end

@implementation CXRVoice

+ (CXRVoice*)shared
{
    static CXRVoice* voice = nil;
    if (voice == nil)
    {
        voice = [[CXRVoice alloc] init];
        voice.text = @"";
    }
    return voice;
}

- (void)start
{
    if (self.state == 1)
        return;
    self.text = @"";
    self.state = 1;
    self.session = self.session + 1;
    int session = self.session;
    CXRVoice* voice = self;
    [SFSpeechRecognizer requestAuthorization:^(SFSpeechRecognizerAuthorizationStatus status) {
        dispatch_async(dispatch_get_main_queue(), ^{
            if (voice.session != session || voice.state != 1)
                return;
            if (status != SFSpeechRecognizerAuthorizationStatusAuthorized)
            {
                voice.state = 3;
                return;
            }
            [[AVAudioSession sharedInstance] requestRecordPermission:^(BOOL granted) {
                dispatch_async(dispatch_get_main_queue(), ^{
                    if (voice.session != session || voice.state != 1)
                        return;
                    if (!granted)
                    {
                        voice.state = 3;
                        return;
                    }
                    [voice listen];
                });
            }];
        });
    }];
}

- (void)listen
{
    if (self.recognizer == nil)
        self.recognizer = [[SFSpeechRecognizer alloc] init];
    if (self.recognizer == nil || !self.recognizer.isAvailable)
    {
        self.state = 3;
        return;
    }
    AVAudioSession* audio = [AVAudioSession sharedInstance];
    [audio setCategory:AVAudioSessionCategoryPlayAndRecord mode:AVAudioSessionModeDefault
        options:AVAudioSessionCategoryOptionDefaultToSpeaker | AVAudioSessionCategoryOptionAllowBluetooth error:nil];
    [audio setActive:YES error:nil];

    self.engine = [[AVAudioEngine alloc] init];
    self.request = [[SFSpeechAudioBufferRecognitionRequest alloc] init];
    self.request.shouldReportPartialResults = YES;
    AVAudioInputNode* input = self.engine.inputNode;
    AVAudioFormat* format = [input outputFormatForBus:0];
    if (format.sampleRate <= 0 || format.channelCount == 0)
    {
        [self finish:3];
        return;
    }
    SFSpeechAudioBufferRecognitionRequest* request = self.request;
    [input installTapOnBus:0 bufferSize:1024 format:format block:^(AVAudioPCMBuffer* buffer, AVAudioTime* when) {
        [request appendAudioPCMBuffer:buffer];
    }];
    int session = self.session;
    CXRVoice* voice = self;
    self.task = [self.recognizer recognitionTaskWithRequest:self.request
        resultHandler:^(SFSpeechRecognitionResult* result, NSError* error) {
        dispatch_async(dispatch_get_main_queue(), ^{
            if (voice.session != session)
                return;
            if (result != nil)
                voice.text = result.bestTranscription.formattedString;
            if (voice.state == 1 && (error != nil || (result != nil && result.isFinal)))
                [voice finish:(error != nil && voice.text.length == 0 ? 3 : 0)];
        });
    }];
    [self.engine prepare];
    NSError* error = nil;
    if (![self.engine startAndReturnError:&error])
        [self finish:3];
}

// Stops listening, leaving the text, and gives the sound back to playback alone.
- (void)finish:(int)state
{
    self.session = self.session + 1;
    if (self.engine != nil)
    {
        [self.engine.inputNode removeTapOnBus:0];
        [self.engine stop];
    }
    [self.request endAudio];
    [self.task cancel];
    self.engine = nil;
    self.request = nil;
    self.task = nil;
    self.state = state;
    [[AVAudioSession sharedInstance] setCategory:AVAudioSessionCategoryPlayback error:nil];
}

@end

extern "C" void CXRVoice_Start()
{
    [[CXRVoice shared] start];
}

extern "C" void CXRVoice_Stop()
{
    CXRVoice* voice = [CXRVoice shared];
    if (voice.state == 1)
        [voice finish:0];
}

extern "C" int CXRVoice_State()
{
    return [CXRVoice shared].state;
}

// The caller frees it.
extern "C" const char* CXRVoice_Text()
{
    return CXRCopy([CXRVoice shared].text);
}
