#import <AppKit/AppKit.h>

// Rasterize the configured image, without reading desktop icons or other windows.
BOOL PMLoadImage(NSURL *url, NSDictionary *options, int w, int h, NSRect workArea, CGFloat scale);
CGImageRef PMFrame(float x, float y, float glow, int transparency) CF_RETURNS_RETAINED;
