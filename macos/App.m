#import <AppKit/AppKit.h>
#import <Carbon/Carbon.h>
#import <QuartzCore/QuartzCore.h>
#import <UniformTypeIdentifiers/UniformTypeIdentifiers.h>
#import "PeekMat.h"
#import "Wallpaper.h"

static NSString *T(NSString *english, NSString *chinese) {
    return [NSLocale.preferredLanguages.firstObject hasPrefix:@"zh"] ? chinese : english;
}

static NSString * const settingsKey = @"placement";
static const int defaultTransparency = 72;

@interface PMApp : NSObject <NSApplicationDelegate, NSMenuDelegate>
- (void)hover;
- (void)leave;
- (void)press:(NSEvent *)event;
- (void)drag;
- (void)releaseMat;
- (void)showMenu:(NSEvent *)event;
- (void)wheel:(NSEvent *)event;
- (void)toggle:(id)sender;
- (void)refresh:(id)sender;
@end

@interface PMView : NSView
@property(nonatomic,weak) PMApp *owner;
@property(nonatomic,strong) NSTrackingArea *tracking;
@end

@implementation PMView
- (BOOL)acceptsFirstMouse:(NSEvent *)event { return YES; }
- (BOOL)acceptsFirstResponder { return NO; }
- (void)updateTrackingAreas {
    [super updateTrackingAreas];
    if (_tracking) [self removeTrackingArea:_tracking];
    _tracking = [[NSTrackingArea alloc] initWithRect:NSZeroRect
        options:NSTrackingMouseEnteredAndExited | NSTrackingMouseMoved |
                NSTrackingActiveAlways | NSTrackingInVisibleRect owner:self userInfo:nil];
    [self addTrackingArea:_tracking];
}
- (void)mouseMoved:(NSEvent *)event { [_owner hover]; }
- (void)mouseEntered:(NSEvent *)event { [_owner hover]; }
- (void)mouseExited:(NSEvent *)event { [_owner leave]; }
- (void)mouseDown:(NSEvent *)event { [_owner press:event]; }
- (void)mouseDragged:(NSEvent *)event { [_owner drag]; }
- (void)mouseUp:(NSEvent *)event { [_owner releaseMat]; }
- (void)rightMouseDown:(NSEvent *)event { [_owner showMenu:event]; }
- (void)scrollWheel:(NSEvent *)event { [_owner wheel:event]; }
@end

static OSStatus toggleHotKey(EventHandlerCallRef next, EventRef event, void *context) {
    EventHotKeyID key;
    if (GetEventParameter(event, kEventParamDirectObject, typeEventHotKeyID, NULL,
                          sizeof(key), NULL, &key) != noErr || key.signature != 'PkMt')
        return eventNotHandledErr;
    [(__bridge PMApp *)context toggle:nil];
    return noErr;
}

extern BOOL PMTestCore(void);
extern BOOL PMTestWallpaper(void);

@implementation PMApp {
    NSPanel *_panel;
    PMView *_view;
    NSStatusItem *_status;
    NSMenu *_menu;
    NSMenuItem *_switchItem, *_sliderLabel, *_notice;
    NSMutableArray<NSMenuItem *> *_choices;
    NSSlider *_slider;
    EventHotKeyRef _hotkey;
    EventHandlerRef _handler;
    NSScreen *_screen;
    NSURL *_manualURL;
    NSRect _area;
    CGFloat _scale, _scroll;
    NSInteger _finish, _transparency;
    BOOL _ready, _covered, _hover, _held, _moving, _testing;
    NSTimer *_timer;
    NSTimeInterval _lastTick, _entered, _lastMove;
    NSPoint _light, _target;
    float _glow;
}

- (void)applicationDidFinishLaunching:(NSNotification *)notification {
    NSArray *args = NSProcessInfo.processInfo.arguments;
    _testing = args.count == 3 && [args[1] isEqualToString:@"--smoke-test"] &&
               [[NSUUID alloc] initWithUUIDString:args[2]] != nil;
    _covered = YES;
    _panel = [[NSPanel alloc] initWithContentRect:NSMakeRect(0,0,1,1)
        styleMask:NSWindowStyleMaskBorderless | NSWindowStyleMaskNonactivatingPanel
        backing:NSBackingStoreBuffered defer:NO];
    _panel.opaque = NO;
    _panel.hasShadow = NO;
    _panel.backgroundColor = NSColor.clearColor;
    _panel.acceptsMouseMovedEvents = YES;
    _panel.hidesOnDeactivate = NO;
    _panel.releasedWhenClosed = NO;
    _panel.level = CGWindowLevelForKey(kCGDesktopIconWindowLevelKey) + 1;
    _panel.collectionBehavior = NSWindowCollectionBehaviorStationary |
        NSWindowCollectionBehaviorCanJoinAllSpaces | NSWindowCollectionBehaviorIgnoresCycle;
    _panel.animationBehavior = NSWindowAnimationBehaviorNone;
    _panel.excludedFromWindowsMenu = YES;
    _view = [[PMView alloc] initWithFrame:_panel.contentView.bounds];
    _view.owner = self;
    _view.layer = [CALayer layer];
    _view.wantsLayer = YES;
    _view.layer.magnificationFilter = kCAFilterNearest;
    _view.layer.minificationFilter = kCAFilterNearest;
    _panel.contentView = _view;
    [self installMenu];
    if (_testing) {
        dispatch_async(dispatch_get_main_queue(), ^{ [self runSmoke:args[2]]; });
        return;
    }
    [self refresh:nil];
    [NSNotificationCenter.defaultCenter addObserver:self selector:@selector(displayChanged:)
        name:NSApplicationDidChangeScreenParametersNotification object:nil];
    NSNotificationCenter *workspace = NSWorkspace.sharedWorkspace.notificationCenter;
    [workspace addObserver:self selector:@selector(displayChanged:) name:NSWorkspaceActiveSpaceDidChangeNotification object:nil];
    [workspace addObserver:self selector:@selector(displayChanged:) name:NSWorkspaceDidWakeNotification object:nil];
    if (!_ready) [self explain];
}

- (void)applicationWillTerminate:(NSNotification *)notification {
    [self save];
    [_timer invalidate];
    if (_hotkey) UnregisterEventHotKey(_hotkey);
    if (_handler) RemoveEventHandler(_handler);
    [NSStatusBar.systemStatusBar removeStatusItem:_status];
    [NSNotificationCenter.defaultCenter removeObserver:self];
    [NSWorkspace.sharedWorkspace.notificationCenter removeObserver:self];
}

- (NSMenuItem *)item:(NSString *)name action:(SEL)action {
    NSMenuItem *item = [_menu addItemWithTitle:name action:action keyEquivalent:@""];
    item.target = self;
    return item;
}

- (void)installMenu {
    _menu = [NSMenu new];
    _menu.delegate = self;
    _menu.autoenablesItems = NO;
    _status = [NSStatusBar.systemStatusBar statusItemWithLength:NSVariableStatusItemLength];
    NSImage *icon = [NSImage imageWithSystemSymbolName:@"square.stack.3d.up" accessibilityDescription:@"PeekMat"];
    if (icon) _status.button.image = icon;
    else _status.button.title = @"PeekMat";
    _status.button.toolTip = @"PeekMat";
    _status.menu = _menu;
    EventTypeSpec event = {kEventClassKeyboard, kEventHotKeyPressed};
    EventHotKeyID key = {'PkMt', 1};
    if (InstallApplicationEventHandler(toggleHotKey, 1, &event, (__bridge void *)self, &_handler) == noErr)
        RegisterEventHotKey(kVK_ANSI_M, controlKey | optionKey, key, GetApplicationEventTarget(), 0, &_hotkey);
    _notice = [self item:T(@"Choose a static wallpaper to begin", @"请先选择当前的静态壁纸") action:NULL];
    _notice.enabled = NO;
    _switchItem = [self item:@"PeekMat" action:@selector(toggle:)];
    [self item:T(@"Center mat", @"桌垫居中") action:@selector(center:)];
    [_menu addItem:NSMenuItem.separatorItem];
    _choices = [NSMutableArray array];
    for (NSString *name in @[T(@"Flexible PVC rug",@"柔软 PVC 地毯"), T(@"Liquid glass",@"液态玻璃"),
                              T(@"Polished acrylic",@"抛光亚克力"), T(@"Clear film",@"透明薄膜")]) {
        NSMenuItem *item = [self item:name action:@selector(chooseFinish:)];
        item.tag = _choices.count;
        [_choices addObject:item];
    }
    [_menu addItem:NSMenuItem.separatorItem];
    _sliderLabel = [self item:@" " action:NULL];
    _sliderLabel.enabled = NO;
    _slider = [NSSlider sliderWithValue:defaultTransparency minValue:0 maxValue:100
                                 target:self action:@selector(slide:)];
    _slider.continuous = YES;
    _slider.frame = NSMakeRect(16, 4, 206, 20);
    NSView *row = [[NSView alloc] initWithFrame:NSMakeRect(0,0,238,30)];
    [row addSubview:_slider];
    [self item:@"" action:NULL].view = row;
    [_menu addItem:NSMenuItem.separatorItem];
    [self item:T(@"Reload system wallpaper", @"重新载入系统壁纸") action:@selector(systemImage:)];
    [self item:T(@"Choose matching image…", @"选择相同的壁纸图片…") action:@selector(selectImage:)];
    [_menu addItem:NSMenuItem.separatorItem];
    [self item:T(@"Quit PeekMat", @"退出 PeekMat") action:@selector(quit:)].keyEquivalent = @"q";
}

- (void)syncMenu {
    _notice.hidden = _ready;
    _switchItem.enabled = _ready;
    NSString *title = _covered ? T(@"Lift mat", @"掀开桌垫") : T(@"Cover icons", @"盖回桌垫");
    _switchItem.title = _hotkey ? [title stringByAppendingString:@"     ⌃⌥M"] : title;
    for (NSMenuItem *item in _choices) item.state = item.tag == _finish ? NSControlStateValueOn : NSControlStateValueOff;
    _slider.integerValue = _transparency;
    _sliderLabel.title = [NSString stringWithFormat:@"%@    %ld%%", T(@"Hover transparency", @"悬停透明度"), (long)_transparency];
}

- (void)menuWillOpen:(NSMenu *)menu { [self leave]; [self syncMenu]; }
- (void)quit:(id)sender { [NSApp terminate:self]; }
- (void)showMenu:(NSEvent *)event {
    [self stop];
    [self paint];
    [NSMenu popUpContextMenu:_menu withEvent:event forView:_view];
}
- (void)toggle:(id)sender {
    if (!_ready) { [self explain]; return; }
    [self stop];
    _covered = !_covered;
    if (_covered) { [self paint]; [_panel orderFrontRegardless]; }
    else [_panel orderOut:nil];
    [self syncMenu];
}
- (void)center:(id)sender {
    PMBox b;
    if (!_ready || !pm_box(&b)) { [self explain]; return; }
    [self stop];
    pm_place(round(NSMidX(_area)-b.w*.5), round(NSMidY(_area)-b.h*.5), b.w, b.h, (int)_finish);
    _covered = YES;
    [self paint];
    [_panel orderFrontRegardless];
    [self save];
}
- (void)chooseFinish:(NSMenuItem *)item {
    _finish = item.tag;
    PMBox b;
    if (_ready && pm_box(&b)) {
        [self stop];
        pm_place(b.x, b.y, b.w, b.h, (int)_finish);
        [self paint];
        [self save];
    }
    [self syncMenu];
}
- (void)slide:(NSSlider *)sender {
    _transparency = MAX(0, MIN(100, (int)round(sender.doubleValue)));
    [self syncMenu];
    [self paint];
    [self save];
}
- (void)wheel:(NSEvent *)event {
    if (!(event.modifierFlags & NSEventModifierFlagControl)) return;
    _scroll += event.scrollingDeltaY / (event.hasPreciseScrollingDeltas ? 10 : 1);
    int ticks = (int)_scroll;
    if (!ticks) return;
    _scroll -= ticks;
    _slider.integerValue = MAX(0, MIN(100, _transparency + 5*ticks));
    [self slide:_slider];
}

- (void)explain {
    NSAlert *alert = [NSAlert new];
    alert.messageText = T(@"Choose your current wallpaper", @"请选择当前壁纸");
    alert.informativeText = T(@"PeekMat could not load a still image from macOS. Choose the same image as your desktop, or use the menu bar to try again later. Your wallpaper will stay unchanged.",
        @"macOS 没有提供可用的静态壁纸。可以选择与桌面相同的图片，或稍后从菜单栏重试。PeekMat 不会更改系统壁纸。");
    [alert addButtonWithTitle:T(@"Choose image…", @"选择图片…")];
    [alert addButtonWithTitle:T(@"Later", @"稍后")];
    [NSApp activate];
    if ([alert runModal] == NSAlertFirstButtonReturn) [self selectImage:nil];
}
- (void)selectImage:(id)sender {
    NSOpenPanel *pick = NSOpenPanel.openPanel;
    pick.allowedContentTypes = @[UTTypeImage];
    pick.allowsMultipleSelection = NO;
    pick.canChooseDirectories = NO;
    [NSApp activate];
    if ([pick runModal] != NSModalResponseOK) return;
    _manualURL = pick.URL;
    [self refresh:nil];
    if (!_ready) NSBeep();
}
- (void)systemImage:(id)sender {
    _manualURL = nil;
    [self refresh:nil];
    if (!_ready) [self explain];
}
- (void)displayChanged:(NSNotification *)notification {
    [NSObject cancelPreviousPerformRequestsWithTarget:self selector:@selector(refresh:) object:nil];
    [self performSelector:@selector(refresh:) withObject:nil afterDelay:.4];
}
- (void)save {
    PMBox b;
    if (_testing || !_ready || !pm_box(&b)) return;
    [NSUserDefaults.standardUserDefaults setObject:@[@(b.x/_scale), @(b.y/_scale), @(b.w/_scale),
        @(b.h/_scale), @(_finish), @(_transparency)] forKey:settingsKey];
}
- (void)refresh:(id)sender {
    [self stop];
    _screen = NSScreen.screens.firstObject;
    _scale = _screen.backingScaleFactor;
    NSRect frame = _screen.frame, visible = _screen.visibleFrame;
    _area = NSMakeRect(round((NSMinX(visible)-NSMinX(frame))*_scale),
                       round((NSMaxY(frame)-NSMaxY(visible))*_scale),
                       round(NSWidth(visible)*_scale), round(NSHeight(visible)*_scale));
    NSWorkspace *workspace = NSWorkspace.sharedWorkspace;
    NSURL *url = _manualURL ?: [workspace desktopImageURLForScreen:_screen];
    NSDictionary *options = [workspace desktopImageOptionsForScreen:_screen];
    _ready = _screen && PMLoadImage(url, options, round(frame.size.width*_scale),
                                    round(frame.size.height*_scale), _area, _scale);
    NSArray *settings = _testing ? nil : [NSUserDefaults.standardUserDefaults arrayForKey:settingsKey];
    BOOL restore = settings.count == 6;
    for (id value in settings) if (![value isKindOfClass:NSNumber.class] ||
        !isfinite([value doubleValue]) || fabs([value doubleValue]) > 100000) restore = NO;
    _finish = restore ? MAX(0, MIN(3, [settings[4] integerValue])) : 0;
    _transparency = restore ? MAX(0, MIN(100, [settings[5] integerValue])) : defaultTransparency;
    int w = round((restore ? [settings[2] doubleValue] : 580)*_scale);
    int h = round((restore ? [settings[3] doubleValue] : 360)*_scale);
    int x = round(restore ? [settings[0] doubleValue]*_scale : NSMidX(_area)-w*.5);
    int y = round(restore ? [settings[1] doubleValue]*_scale : NSMidY(_area)-h*.5);
    _ready = _ready && pm_place(x, y, w, h, (int)_finish);
    if (_ready && _covered) { [self paint]; [_panel orderFrontRegardless]; }
    else [_panel orderOut:nil];
    [self syncMenu];
}
- (NSPoint)pointer {
    NSPoint p = NSEvent.mouseLocation;
    return NSMakePoint(floor((p.x-NSMinX(_screen.frame))*_scale),
                       floor((NSMaxY(_screen.frame)-p.y)*_scale));
}
- (void)paint {
    PMBox box;
    if (!_covered || !_ready || !pm_box(&box)) return;
    CGImageRef image = PMFrame(_light.x, _light.y, _glow, (int)_transparency);
    if (!image) { [_panel orderOut:nil]; _ready = NO; return; }
    NSRect rect = NSMakeRect(NSMinX(_screen.frame)+(box.x-box.pad)/_scale,
                            NSMaxY(_screen.frame)-(box.y+box.h+box.pad)/_scale,
                            (box.w+2*box.pad)/_scale, (box.h+2*box.pad)/_scale);
    [CATransaction begin];
    [CATransaction setDisableActions:YES];
    if (!NSEqualRects(_panel.frame,rect)) [_panel setFrame:rect display:NO];
    _view.layer.contentsScale = _scale;
    _view.layer.contents = (__bridge id)image;
    [CATransaction commit];
    CGImageRelease(image);
}
- (void)startTimer {
    if (_timer) return;
    _lastTick = CACurrentMediaTime();
    _timer = [NSTimer timerWithTimeInterval:1.0/60 target:self selector:@selector(tick:)
                                   userInfo:nil repeats:YES];
    [NSRunLoop.mainRunLoop addTimer:_timer forMode:NSRunLoopCommonModes];
}
- (void)pause { [_timer invalidate]; _timer = nil; }
- (void)stop {
    [self pause];
    pm_flatten();
    _hover = _held = _moving = NO;
    _glow = 0;
}
- (void)hover {
    if (_moving || !_covered || !_ready || _testing) return;
    NSPoint p = [self pointer];
    if (!pm_hit(p.x,p.y)) { [self leave]; return; }
    if (!_hover) {
        _entered = CACurrentMediaTime();
        _hover = YES;
        _light = p;
    }
    _target = p;
    [self startTimer];
}
- (void)leave {
    if (!_hover || _moving) return;
    [self stop];
    [self paint];
}
- (void)press:(NSEvent *)event {
    if (event.modifierFlags & NSEventModifierFlagControl) { [self showMenu:event]; return; }
    NSPoint p = [self pointer];
    BOOL shift = (event.modifierFlags & NSEventModifierFlagShift) != 0;
    [self stop];
    if ((event.clickCount == 2 && !shift && _finish == 0) || !pm_begin(p.x, p.y, shift)) {
        [self paint];
        [self hover];
        return;
    }
    _held = _moving = _hover = YES;
    _glow = 1;
    _light = _target = p;
    _lastMove = CACurrentMediaTime();
    [self startTimer];
    [self paint];
}
- (void)drag {
    if (!_held) return;
    _lastMove = CACurrentMediaTime();
    [self startTimer];
}
- (void)releaseMat {
    if (!_held) return;
    NSPoint p = [self pointer];
    pm_step(p.x,p.y,MAX(.001, CACurrentMediaTime()-_lastTick));
    _held = NO;
    pm_release();
    [self save];
    [self startTimer];
    _lastTick = CACurrentMediaTime();
}
- (void)tick:(NSTimer *)timer {
    NSTimeInterval now = CACurrentMediaTime();
    double dt = now - _lastTick;
    _lastTick = now;
    if (_moving) {
        if (_held && !(NSEvent.pressedMouseButtons & 1)) { [self releaseMat]; return; }
        NSPoint p = [self pointer];
        if (_held) _light = p;
        if (pm_step(p.x,p.y,dt) <= 0) {
            [self stop];
            [self hover];
            if (_hover) { _glow = 1; _entered = now - .2; }
        } else if (_held && now - _lastMove > .8) [self pause];
    } else if (_hover) {
        float f = MIN(1,(now - _entered)/.115);
        _glow = f*(2-f);
        float blend = 1-exp(-dt/.036);
        _light.x += (_target.x-_light.x)*blend;
        _light.y += (_target.y-_light.y)*blend;
        if (hypot(_target.x-_light.x,_target.y-_light.y) < .4 && f == 1) {
            _light = _target;
            [self pause];
        }
    } else [self pause];
    [self paint];
}

// Inspect only the image fed to our own panel. No screen recording access.
- (NSData *)framePixels {
    CGImageRef frame = (__bridge CGImageRef)_view.layer.contents;
    if (!frame) return nil;
    return CFBridgingRelease(CGDataProviderCopyData(CGImageGetDataProvider(frame)));
}
- (BOOL)checkPanelFrames {
    PMBox b;
    if (!pm_box(&b)) return NO;
    int w = MIN(b.w, (int)(360*_scale)), h = MIN(b.h, (int)(240*_scale));
    if (!pm_place(b.x,b.y,w,h,0) || !pm_box(&b)) return NO;
    [self paint];
    NSData *idle = [self framePixels];
    if (idle.length != (NSUInteger)b.w*b.h*4) return NO;
    _light = NSMakePoint(b.x+b.w/2, b.y+b.h/2);
    _glow = 1;
    [self paint];
    NSData *lit = [self framePixels];
    if (lit.length != idle.length || [lit isEqualToData:idle]) return NO;
    int inset = (int)(20*_scale);
    if (!pm_begin(b.x+inset,b.y+inset,0)) return NO;
    for (int i=1; i<=18; ++i) {
        if (pm_step(b.x+inset+i*b.w/30,b.y+inset+i*b.h/30,1.f/30) != 1) return NO;
    }
    [self paint];
    if (!pm_box(&b) || b.pad <= 0) return NO;
    NSData *lifted = [self framePixels];
    int stride = b.w+2*b.pad;
    if (lifted.length != (NSUInteger)stride*(b.h+2*b.pad)*4) return NO;
    const uint32_t *pixels = lifted.bytes;
    if ((pixels[(b.pad+inset)*stride+b.pad+inset] >> 24) == 255) return NO;
    pm_release();
    for (int i=0; i<24; ++i) if (pm_step(0,0,1.f/30) < 0) return NO;
    _glow = 0;
    [self paint];
    return pm_box(&b) && b.pad == 0 && [[self framePixels] isEqualToData:idle];
}
- (void)runSmoke:(NSString *)identifier {
    BOOL core = PMTestCore(), bitmap = PMTestWallpaper();
    BOOL ok = core && bitmap;
    [self refresh:nil];
    BOOL systemImageLoaded = _ready;
    if (!_ready && _screen) {
        int w = NSWidth(_screen.frame)*_scale, h = NSHeight(_screen.frame)*_scale;
        NSMutableData *fixture = [NSMutableData dataWithLength:(NSUInteger)w*h*4];
        _ready = pm_background(fixture.bytes,w,h,_scale,_area.origin.x,_area.origin.y,
                               _area.size.width,_area.size.height) && pm_place(130,140,510,330,0);
        if (_ready) { [self paint]; [_panel orderFrontRegardless]; }
    }
    BOOL frames = _ready && [self checkPanelFrames];
    ok = ok && frames && _status.button && _panel.visible && _view.layer.contents &&
         _panel.level < NSNormalWindowLevel && !_panel.hasShadow;
    if (ok) {
        [self toggle:nil];
        ok = !_panel.visible;
        [self toggle:nil];
        ok = ok && _panel.visible;
        for (NSMenuItem *choice in _choices) {
            [self chooseFinish:choice];
            ok = ok && choice.state == NSControlStateValueOn && _view.layer.contents;
        }
        _slider.integerValue = 91;
        [self slide:_slider];
        ok = ok && _transparency == 91;
    }
    NSString *path = [NSTemporaryDirectory() stringByAppendingPathComponent:
        [@"PeekMat-smoke-" stringByAppendingString:identifier]];
    NSString *report = [NSString stringWithFormat:@"%@ AppKit panel %d, renderer %d, ImageIO %d, hover/peel/restore %d, system wallpaper %@, hotkey %@",
        ok ? @"PASS" : @"FAIL", (int)_panel.visible, core, bitmap, frames, systemImageLoaded ? @"loaded" : @"unavailable (fixture used)",
        _hotkey ? @"registered" : @"unavailable"];
    [report writeToFile:path atomically:YES encoding:NSUTF8StringEncoding error:NULL];
    dispatch_async(dispatch_get_main_queue(), ^{ [NSApp terminate:nil]; });
}
@end

int main(int argc, const char *argv[]) {
    @autoreleasepool {
        NSApplication *application = NSApplication.sharedApplication;
        [application setActivationPolicy:NSApplicationActivationPolicyAccessory];
        __attribute__((objc_precise_lifetime)) PMApp *delegate = [PMApp new];
        application.delegate = delegate;
        [application run];
        (void)delegate;
    }
    return 0;
}
