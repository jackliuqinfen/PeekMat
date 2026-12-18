#pragma once
#include <stdint.h>

// Called only from AppKit's main thread. All coordinates are top-down backing
// pixels on the primary screen. Colours are premultiplied BGRA in sRGB.
typedef struct { int x, y, w, h, pad; } PMBox;
int pm_background(const uint32_t *bgra, int w, int h, float scale,
                  int left, int top, int visibleWidth, int visibleHeight);
int pm_place(int x, int y, int w, int h, int finish);
int pm_box(PMBox *box);
int pm_hit(int x, int y);
int pm_begin(int x, int y, int shift);
int pm_step(int x, int y, float seconds);
void pm_release(void);
void pm_flatten(void);
int pm_render(uint32_t *bgra, int count, float lightX, float lightY, float strength, int transparency);
