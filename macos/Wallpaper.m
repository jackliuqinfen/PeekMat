#import "Wallpaper.h"
#import "PeekMat.h"
#import <ImageIO/ImageIO.h>

static const CGBitmapInfo format = kCGBitmapByteOrder32Little | kCGImageAlphaPremultipliedFirst;

BOOL PMLoadImage(NSURL *url, NSDictionary *options, int w, int h, NSRect workArea, CGFloat scale) {
    if (!url.isFileURL || w < 1 || h < 1 || (int64_t)w*h > 64000000) return NO;
    CGImageSourceRef source = CGImageSourceCreateWithURL((__bridge CFURLRef)url, NULL);
    if (!source) return NO;
    // Apply EXIF orientation, including photos shot vertically.
    NSDictionary *decode = @{
        (__bridge NSString *)kCGImageSourceCreateThumbnailFromImageAlways: @YES,
        (__bridge NSString *)kCGImageSourceCreateThumbnailWithTransform: @YES,
        (__bridge NSString *)kCGImageSourceThumbnailMaxPixelSize: @(MAX(8192, MAX(w,h)))
    };
    CGImageRef image = CGImageSourceCreateThumbnailAtIndex(source, 0, (__bridge CFDictionaryRef)decode);
    CFRelease(source);
    if (!image) return NO;
    CGColorSpaceRef space = CGColorSpaceCreateWithName(kCGColorSpaceSRGB);
    CGContextRef ctx = CGBitmapContextCreate(NULL, w, h, 8, (size_t)w*4, space, format);
    CGColorSpaceRelease(space);
    if (!ctx) { CGImageRelease(image); return NO; }
    NSColor *color = options[NSWorkspaceDesktopImageFillColorKey] ?: NSColor.blackColor;
    CGContextSetFillColorWithColor(ctx, color.CGColor);
    CGContextFillRect(ctx, CGRectMake(0, 0, w, h));
    CGFloat iw = CGImageGetWidth(image), ih = CGImageGetHeight(image);
    NSNumber *mode = options[NSWorkspaceDesktopImageScalingKey];
    NSImageScaling scaling = mode ? mode.integerValue : NSImageScaleProportionallyUpOrDown;
    BOOL clip = [options[NSWorkspaceDesktopImageAllowClippingKey] ?: @YES boolValue];
    if (scaling == NSImageScaleAxesIndependently) {
        iw = w;
        ih = h;
    } else if (scaling != NSImageScaleNone) {
        CGFloat ratio = clip ? MAX(w/iw,h/ih) : MIN(w/iw,h/ih);
        if (scaling == NSImageScaleProportionallyDown) ratio = MIN(1.0, ratio);
        iw *= ratio;
        ih *= ratio;
    }
    CGContextSetInterpolationQuality(ctx, kCGInterpolationHigh);
    CGContextDrawImage(ctx, CGRectMake((w-iw)*.5, (h-ih)*.5, iw, ih), image);
    CGImageRelease(image);
    BOOL ok = pm_background(CGBitmapContextGetData(ctx), w, h, scale, (int)workArea.origin.x,
                            (int)workArea.origin.y, (int)workArea.size.width, (int)workArea.size.height);
    CGContextRelease(ctx);
    return ok;
}

CGImageRef PMFrame(float x, float y, float glow, int transparency) {
    PMBox box;
    if (!pm_box(&box)) return NULL;
    int w = box.w + box.pad*2, h = box.h + box.pad*2;
    NSMutableData *data = [NSMutableData dataWithLength:(NSUInteger)w*h*4];
    if (!pm_render(data.mutableBytes, w*h, x, y, glow, transparency)) return NULL;
    CGColorSpaceRef space = CGColorSpaceCreateWithName(kCGColorSpaceSRGB);
    CGDataProviderRef provider = CGDataProviderCreateWithCFData((__bridge CFDataRef)data);
    CGImageRef image = CGImageCreate(w, h, 8, 32, (size_t)w*4, space, format,
                                     provider, NULL, false, kCGRenderingIntentDefault);
    CGDataProviderRelease(provider);
    CGColorSpaceRelease(space);
    return image;
}
