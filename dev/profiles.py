def engine(s,dev):
    point=s.index('    bool saveVpn3PauseSettings(')
    s='#include <charconv>\n#include <cstring>\n#include <map>\n'+s[:point]+(dev/'profile.inl').read_text()+s[point:]
    call='saveVpn3PauseSettings(pauseFile, pauseSettings)'
    assert s.count(call)==3
    s=s.replace(call,'(tc3profile::save(savedPauseSettings,pauseSettings) && (!tc3profile::options.empty() || '+call+'))')
    s=s.replace('auto savedPauseSettings = pauseSettings;', 'tc3profile::report(pauseSettings);\n    auto savedPauseSettings = pauseSettings;')
    s=s.replace('pauseState.editSecond=pauseSettings.secondCabinet;', 'pauseState.saveFailed=tc3profile::failed;\n                pauseState.editSecond=pauseSettings.secondCabinet;')
    s=s.replace('if (previous != pauseSettings || pauseState.saveFailed)\n                        pauseState.saveFailed=false;', '')
    # Exercise the normal capture, resume and save path under the hidden player.
    s=s.replace('pauseSettings.showFps = true;', '''pauseSettings.showFps = true;
                            if(tc3profile::qa){
                                auto& s=pauseSettings;
                                const bool p2=s.secondCabinet;
                                s.master=p2?39:67;
                                s.sensitivity[p2]=p2?157:113;
                                s.mouseAimOffsetX=p2?-13:9;
                                s.mouseAimOffsetY=p2?7:-11;
                                s.sightSize[0]=p2?114:136;
                                s.sightThickness[0]=p2?92:164;
                                s.sharpness=p2?31:48;
                                s.activePad()[vpn3::PadShoot]=p2?8:9;
                            }''')
    s=s.replace('pauseSettings.sight = 2;\n                                pauseState.binding', 'pauseSettings.sight = tc3profile::qa ? (pauseSettings.secondCabinet ? 1 : 3) : 2;\n                                pauseState.binding')
    s=s.replace('input.binding = pauseState.testPanel && pauseState.editSecond ?', 'input.binding = tc3profile::qa && pauseState.editSecond ? KEY_J : pauseState.testPanel && pauseState.editSecond ?')
    return s
