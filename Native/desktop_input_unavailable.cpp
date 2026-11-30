#include "fireuser_livekit.h"

// Keep the ABI available for portal builds without an X11 input provider.
int fu_desktop_bounds(int*, int*) { return -1; }
int fu_input_supported() { return 0; }
int fu_apply_input(int, double, double, int, int) { return -1; }
void fu_release_input() {}

void* fu_keyboard_capture_open(uintptr_t, fu_keyboard_callback) { return nullptr; }
int fu_keyboard_capture_renew(void*, int, int64_t) { return -1; }
void fu_keyboard_capture_close(void*) {}
