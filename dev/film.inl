// TC3's film player requests one 16 KiB block (4096 stereo samples)
// at a time. Two are primed at startup. Keep its stream with the pictures
// even while synchronous calls run extra IOP cycles between two fields.
#include <atomic>
namespace {
    std::atomic<unsigned> tc3FilmRate{0};
}
extern "C" void tc3FilmPacket(unsigned frame, bool prime) {
    static unsigned packet=0;
    static double rate=832, integral=0;
    if (prime) {
        packet=0;
        rate=832;
        integral=0;
    }
    if (++packet>2) {
        const double expected=double(packet-2)*4096/1600;
        const double late=std::clamp(expected-frame,-6.,6.);
        integral=std::clamp(integral+late*2.0,-64.,220.);
        const double target=std::clamp(832.+integral+late*47.,710.,1152.);
        rate+=(target-rate)*0.45;
    }
    tc3FilmRate.store(unsigned(rate+0.5),std::memory_order_relaxed);
}
