from translate import *
def runtime():
 s=(repo/'system256/ps2xRuntime/src/lib/ps2_runtime.cpp').read_text()
 master='vpn3::setting("VPN3_VOLUME_MASTER", 100, 0, 400)'
 if s.count(master)!=1:raise RuntimeError("Cannot locate pause volume")
 s=s.replace(master,'vpn3::setting("VPN3_VOLUME_MASTER", 70, 0, 100)')
 s=s.replace('pauseSettings.master = 175;', 'pauseSettings.master = 60;')
 s=s.replace('if (std::getenv("TC4_SUPER_SYSTEM256"))\n        title = "Time Crisis 4 - Windows Prototype";','title = "Time Crisis 3 - Arcade";').replace('Vampire Night Export - ','Time Crisis 3 - ')
 a=s.index('    static const bool tc4Cabinet',s.index('void PS2Runtime::updateVpn3SmokeInput'))
 b=s.index('\n}',a)
 s=s[:a]+(dev/'input.inl').read_text()+s[b:]
 s=s.replace('pauseState.saveFailed=!tc4bindings::save(pauseSettings,sharedSnapshot);','pauseState.saveFailed=false;')
 s=s.replace('pauseState.practiceReady=!chapterLink && tc4Playing.load();','pauseState.practiceReady=!chapterLink;')
 s=s.replace('time-crisis-4-', 'time-crisis-3-')
 a=s.index('                if (tc4Cabinet)\n                {\n                    if (seat == 0)')
 b=s.index('                aim = applyVpn3Calibration',a)
 c=s.index('\n            }',b)
 s=s[:a]+s[s.index('                    if (seat == 0)',a):b].split('                    continue;')[0]+s[c:]
 s=s.replace('tc4::pedalState(pedal,pauseSettings.pedalHide,tc4Playing.load(),canControl)','canControl && (pedal || IsKeyDown(KEY_SPACE))')
 s=s.replace('if (start[seat])','if (start[seat] || (focused && IsKeyPressed(KEY_ONE)))')
 s=s.replace('if (tc4Cabinet && !m_debugUiDrawCallback)','if (!m_debugUiDrawCallback)')
 a=s.index('    constexpr auto trigger =',s.index('static ps2x::iop::ArcadeGun tc4Gun'))
 b=s.index('\n}',a)
 s=s[:a]+'''    const auto buttons=uint16_t((fire?1:0)|(pedal?0x1000:0)|(start?0x80:0));
    if(!aim.on_screen) return {buttons,0,0};
    // Continue targets are centered 4:3 sprites. Keep the screen reticle
    // unchanged and invert the sprite transform only for the JVS sample.
    double dx=aim.normalized.x-.5;
    if(centeredMenu){
        if(dx<-.375 || dx>.375)return {buttons,0,0};
        dx*=4./3.;
    }
    auto x=uint16_t(std::clamp(std::lround(510+dx*1024),1L,1023L));
    auto y=uint16_t(std::clamp(std::lround(125-(aim.normalized.y-.5)*256),1L,255L));
    return {buttons,x,y};'''+s[b:]
 s=s.replace('if (ps2Vif1Active() && std::getenv("TC4_SUPER_SYSTEM256") &&','if (ps2Vif1Active() && std::getenv("TC3_DVD") &&')
 s=s.replace('tc4Gun(const vpn3::Aim &aim, bool fire, bool start, bool pedal)', 'tc4Gun(const vpn3::Aim &aim, bool fire, bool start, bool pedal, bool centeredMenu=false)')
 s=s.replace('void PS2Runtime::updateVpn3SmokeInput(', 'std::atomic<bool> tc3PeerLamp{false}; static std::atomic<bool> tc3Photo{false},tc3Continue{false};\nvoid PS2Runtime::updateVpn3SmokeInput(')
 s=s.replace('            bool requested = false;\n            if (tc4CaptureRequest', '            bool requested = tc3Photo.exchange(false);\n            if (tc4CaptureRequest')
 s=s.replace('void PS2Runtime::requestStop()\n{','void PS2Runtime::requestStop()\n{\n    tc3Disconnect();')
 s=s.replace('outputSized ? resolution->width : 0','outputSized ? resolution->width / (vpn3::splitScreen() == vpn3::SplitScreen::Off ? 1 : 2) : 0')
 s=s.replace('if (arcadePlay || (hiddenProbe && std::getenv("VPN3_TEST_SIGHT"))) syncCursor();','if (arcadePlay) syncCursor();')
 s=s.replace('if((arcadePlay || (hiddenProbe && std::getenv("TC4_TEST_CHAPTER_TAB"))) && chapterLink){',
             '''if(chapterLink && tc3PeerEnded()){requestStop();break;}
        if((arcadePlay || (hiddenProbe && std::getenv("TC3_QA_PEER_PAUSE"))) && chapterLink){''')
 # Reload is a pedal action on TC3. The edge of the image is still a valid shot.
 s=s.replace('tc4Cabinet ? 0.0 : 0.01, curvature, shotOffset','0.0, curvature, shotOffset')
 s=s.replace('Time Crisis 4 | Link Play','Time Crisis 3 | Link Play')
 s=s.replace('canControl && (pedal || IsKeyDown(KEY_SPACE))','canControl && (pedal || (focused && !dedicatedPad && !rawMode && IsKeyDown(KEY_SPACE)))')
 s=s.replace('focused && IsKeyPressed(KEY_ONE)','focused && !dedicatedPad && !rawMode && IsKeyPressed(KEY_ONE)')
 s=s.replace('canControl && (pedal || (focused && !dedicatedPad && !rawMode && IsKeyDown(KEY_SPACE))));',
             'canControl && (pedal || (focused && !dedicatedPad && !rawMode && IsKeyDown(KEY_SPACE))), tc3Continue.load());')
 s=s.replace('if(tc4Cabinet && cycle && tc4Playing.load())tc4NextWeapon.store(true);','tc3RequestWeapon(cycle);')
 s=s.replace('canControl && (pedal || (focused && !dedicatedPad && !rawMode && IsKeyDown(KEY_SPACE))), tc3Continue.load()', 'tc3Pedal(pedal || (focused && !dedicatedPad && !rawMode && IsKeyDown(KEY_SPACE)),pauseSettings.pedalHide,tc4Playing.load(),canControl), tc3Continue.load()')
 s=s.replace('void PS2Runtime::updateVpn3SmokeInput(', (dev/'controls.inl').read_text()+'\nvoid PS2Runtime::updateVpn3SmokeInput(')
 s=s.replace('auto sharedSnapshot=pauseSettings;',"""auto sharedSnapshot=pauseSettings;
    tc4::musicPercent.store(pauseSettings.music);
    tc4::voicePercent.store(pauseSettings.voice);
    ps2x::iop::detail::setVpn3EffectsVolume(pauseSettings.effects);""")
 s=s.replace("if(tc4Cabinet)tc4PublishGun(guns[0]);","tc4PublishGun(guns[0]);")
 s=s[:s.index('static void tc4SampleGun(')]+(dev/'late_gun.inl').read_text()+'\n'+s[s.index('static ps2x::iop::ArcadeGun tc4Gun('):]
 from diagnostic import engine
 s=engine(s,repo/"system256/tc4-link")
 import chapter_ui
 s=chapter_ui.engine(s)
 from profiles import engine as profile_engine
 s=profile_engine(s,dev)
 s=s.replace('const bool freePlay = tc4Cabinet ? tc4FreePlay() : (practiceChapter || std::getenv("VPN3_FREE_PLAY") != nullptr);','const bool freePlay = tc3op::selection()>=100;')
 s=s.replace('void PS2Runtime::updateVpn3SmokeInput(', (dev/'operator.inl').read_text()+'\nvoid PS2Runtime::updateVpn3SmokeInput(')
 assert 'tc3Continue.load());' in s and 'bool centeredMenu=false' in s
 s+='\nextern "C" bool tc3IsWide(){return tc4wide::active.load(std::memory_order_relaxed);}\n'
 s=s.replace('vpn3::selectedResolution()', 'tc3view::selectedResolution()').replace('vpn3::resolutions','tc3view::resolutions')
 s=s.replace('#include "runtime/vpn3_resolution.h"', '#include "runtime/vpn3_resolution.h"\n'+(dev/'viewport.inl').read_text())
 s=s.replace('settings.arcadeSafe = vpn3::setting("VPN3_ARCADE_SAFE", 0, 0, 1);','settings.arcadeSafe = vpn3::setting("TC3_WIDE",0,0,2);')
 s=s.replace('auto savedPauseSettings = pauseSettings;', 'tc3view::configure(pauseSettings.arcadeSafe,pauseSettings.resolution);\n    auto savedPauseSettings = pauseSettings;')
 s=s.replace('bindings = pauseSettings.bindings;','bindings = pauseSettings.bindings; tc3view::configure(pauseSettings.arcadeSafe,pauseSettings.resolution);')
 s=s.replace('tc4wide::aspect()', 'tc3DisplayAspect()').replace('if(dx<-.375 || dx>.375)return {buttons,0,0};','if(std::abs(dx)>.5*tc3ScreenScale())return {buttons,0,0};').replace('dx*=4./3.;','dx/=tc3ScreenScale();')
 s=s.replace('vpn3::setting("TC3_WIDE",0,0,1)!=0','tc3view::mode.load()!=0')
 return '#include <atomic>\nextern "C" { void tc3MixScene(unsigned,unsigned); int tc3Chapter(unsigned char*,unsigned,unsigned,int); void tc3Disconnect(); bool tc3PeerEnded(); bool tc3LinkParked(); void tc3PauseLink(bool); extern unsigned tc3Gp; void tc3AudioReport(unsigned long long,unsigned,unsigned,unsigned,unsigned,unsigned); }\n'+s
def jvs(s):
 s=s.replace('static const bool tc4Cabinet = std::getenv("TC4_SUPER_SYSTEM256") != nullptr;', 'static const bool tc4Cabinet = true;')
 s=s.replace('const size_t players = take();',r'''static bool shown=false;
                if(!shown){shown=true;std::fprintf(stderr,"[JVS TC3]"); for(size_t i=3;i<end;i++)std::fprintf(stderr," %02x",request[i]);std::fprintf(stderr,"\n");}
                const size_t players = take();''')
 return s

