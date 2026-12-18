#import <AppKit/AppKit.h>
#import "PeekMat.h"
#import "Wallpaper.h"

// Exercised from the signed bundle on both CPU architectures. No screenshots.
BOOL PMTestCore(void) {
    const int w = 800, h = 520;
    NSMutableData *data = [NSMutableData dataWithLength:w*h*4];
    uint32_t *wall = data.mutableBytes;
    for (int i=0; i<w*h; ++i) wall[i] = 0xff000000u | ((12347u*i) & 0xffffff);
    if (!pm_background(wall,w,h,1,0,0,w,h)) return NO;
    for (int finish=0; finish<4; ++finish) {
        if (!pm_place(60,40,440,315,finish) || pm_hit(60,40) || !pm_hit(280,190)) return NO;
        PMBox b;
        if (!pm_box(&b) || b.pad != 0) return NO;
        int n = b.w*b.h;
        NSMutableData *a = [NSMutableData dataWithLength:n*4], *c = [a mutableCopy];
        uint32_t *idle = a.mutableBytes;
        if (!pm_render(idle,n,0,0,0,72) || pm_render(idle,n-1,0,0,0,72)) return NO;
        for (int y=0; y<b.h; ++y)
            for (int x=0; x<b.w; ++x) {
                int i = (b.y+y)*w+b.x+x;
                uint32_t expected = pm_hit(b.x+x,b.y+y) ? wall[i] : 0;
                if (idle[y*b.w+x] != expected) return NO;
            }
        if (!pm_render(c.mutableBytes,n,215,124,1,72) || [a isEqualToData:c]) return NO;
        if (!pm_render(c.mutableBytes,n,215,124,1,100) || ![a isEqualToData:c]) return NO;
        if (!pm_begin(498,220,1) || pm_step(553,220,.016) != 1) return NO;
        pm_release();
        if (!pm_box(&b) || b.w != 495) return NO;
    }
    if (!pm_place(60,40,440,315,0) || !pm_begin(80,60,0)) return NO;
    for (int i=1; i<=36; ++i) if (pm_step(80+7*i,60+5*i,1.f/60) != 1) return NO;
    PMBox b;
    if (!pm_box(&b) || b.pad < 1 || b.x != 60 || b.y != 40) return NO;
    int stride = b.w+2*b.pad, n = stride*(b.h+2*b.pad);
    NSMutableData *frame = [NSMutableData dataWithLength:n*4];
    if (!pm_render(frame.mutableBytes,n,332,240,1,72)) return NO;
    const uint32_t *pixels = frame.bytes;
    if ((pixels[(b.pad+24)*stride+b.pad+25] >> 24) == 255) return NO;
    pm_release();
    for (int i=0; i<50; ++i) if (pm_step(0,0,1.f/60) < 0) return NO;
    if (!pm_box(&b) || b.pad != 0 || !pm_begin(280,190,0)) return NO;
    if (pm_step(350,250,.016) != 1 || !pm_box(&b) || b.x != 130 || b.y != 100) return NO;
    pm_flatten();
    return YES;
}

// Check ImageIO orientation and colour channel order with a real PNG file.
BOOL PMTestWallpaper(void) {
    const int w=320, h=200;
    NSBitmapImageRep *rep = [[NSBitmapImageRep alloc] initWithBitmapDataPlanes:NULL
        pixelsWide:w pixelsHigh:h bitsPerSample:8 samplesPerPixel:4 hasAlpha:YES isPlanar:NO
        colorSpaceName:NSCalibratedRGBColorSpace bytesPerRow:w*4 bitsPerPixel:32];
    if (!rep) return NO;
    uint8_t *bytes = rep.bitmapData;
    for (int i=0;i<w*h;i++) {
        bytes[4*i] = i < w*h/2 ? 255 : 0;
        bytes[4*i+1] = 0;
        bytes[4*i+2] = i < w*h/2 ? 0 : 255;
        bytes[4*i+3] = 255;
    }
    NSURL *url = [NSFileManager.defaultManager.temporaryDirectory URLByAppendingPathComponent:
        [NSUUID.UUID.UUIDString stringByAppendingString:@".png"]];
    NSData *png = [rep representationUsingType:NSBitmapImageFileTypePNG properties:@{}];
    if (![png writeToURL:url atomically:YES]) return NO;
    BOOL ok = PMLoadImage(url,nil,w,h,NSMakeRect(0,0,w,h),1);
    [NSFileManager.defaultManager removeItemAtURL:url error:NULL];
    if (!ok || !pm_place(0,0,w,h,0)) return NO;
    NSMutableData *image = [NSMutableData dataWithLength:w*h*4];
    uint32_t *p = image.mutableBytes;
    if (!pm_render(p,w*h,0,0,0,72)) return NO;
    uint32_t top = p[25*w+100], bottom = p[175*w+100];
    return ((top >> 16)&255) > 200 && (top&255) < 45 &&
           ((bottom >> 16)&255) < 45 && (bottom&255) > 200;
}
