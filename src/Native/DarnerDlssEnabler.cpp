// The same adapter as LmbDlssEnabler.cpp, for Darner. Darner leaves out the same two parameters and resets the same way, but it
// already sends the motion-vector scale in pixels, as DLSS Enabler expects.
// It also corrects the depth and vectors, so a fast car is not repeated on the road beneath it (DarnerGuides.h).
// Installed as OptiScaler\custom\DarnerDlssEnabler\dlssg\nvngx_dlssg.dll.
#define MVEC_SCALE_IN_PIXELS
#define GUIDES_LOG L"OptiScaler-Tools-Darner-FG.log"
#include "LmbDlssEnabler.cpp"
