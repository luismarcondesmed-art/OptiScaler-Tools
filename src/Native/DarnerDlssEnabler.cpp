// The same adapter as LmbDlssEnabler.cpp, for Darner. Darner leaves out the same two parameters and resets the same way, but it
// already sends the motion-vector scale in pixels, as DLSS Enabler expects.
// Installed as OptiScaler\custom\DarnerDlssEnabler\dlssg\nvngx_dlssg.dll.
#define MVEC_SCALE_IN_PIXELS
#include "LmbDlssEnabler.cpp"
