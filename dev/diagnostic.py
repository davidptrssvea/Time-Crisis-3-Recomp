from pathlib import Path
dev=Path(__file__).parent

def edit(s,a,b):
    if a not in s:raise ValueError(a)
    return s.replace(a,b)

def engine(s,link):
    s='#include "'+(dev/'gun_display.h').as_posix()+'"\n'+s
    s=edit(s,'std::atomic<bool> tc3PeerLamp{false};',(dev/'gun_profile.h').read_text().replace('#pragma once','')+'\nstd::atomic<bool> tc3PeerLamp{false};')
    s=edit(s,'    tc4bindings::init(pauseSettings);',r'''    tc4bindings::init(pauseSettings);
    tc3gun::Guide gunProfile;
    bool releaseGun=false;
    if(mode=='s'||mode=='r')gunProfile.load(tc3gun::file(mode=='s'?3:1,pauseSettings.secondCabinet));
    std::chrono::steady_clock::time_point lastKick{};
    if(!pauseSettings.secondCabinet){
        auto& p2=pauseSettings.peerPointer;
        p2=pauseSettings.keysFor(false,false);
        p2[2]=54;p2[3]=50;
        for(size_t i=0;i<pauseSettings.peerKeyboard.size();++i){
            auto mouse=std::string("TC3_MOUSE2_")+(vpn3::controlBindings[i].environment+10);
            p2[i]=vpn3::setting(mouse.c_str(),p2[i],-5,348);
            auto key=std::string("TC3_P2_")+(vpn3::controlBindings[i].environment+10);
            auto& v=pauseSettings.peerKeyboard[i];
            v=vpn3::setting(key.c_str(),v,0,348);
        }
        pauseSettings.sensitivity[1]=vpn3::setting("TC3_SENS2",100,10,300);
    }''')
    s=edit(s,'if(rawMode==3)pointer={vpn3::framePoint(dstRect.x,dstRect.width,device.x),vpn3::framePoint(dstRect.y,dstRect.height,device.y)};',
           'if(rawMode==1 || rawMode==3)pointer=tc3gun::cursor({device.x,device.y},rawMode,{dstRect.x,dstRect.y,dstRect.width,dstRect.height},screenWidth,screenHeight,gunProfile.transform);')
    s=edit(s,'if(pauseState.chooseTest && std::getenv("TC4_TEST_DUAL")){','''if(std::getenv("TC3_QA_INPUT")){
                                pauseState.testLayout=chapterLink?0:vpn3::setting("TC3_QA_INPUT",0,0,6);
                                pauseState.chooseTest=false;
                                pauseState.inputTest=true;
                            }else if(pauseState.chooseTest && std::getenv("TC4_TEST_DUAL")){''')
    s=edit(s,'if(!std::getenv("TC4_TEST_DUAL"))pauseSettings.border', 'if(!std::getenv("TC4_TEST_DUAL") && !std::getenv("TC3_QA_INPUT"))pauseSettings.border')
    s=edit(s,'gpuPresentation && (arcadePlay || pauseTestTick)', 'gpuPresentation && (arcadePlay || pauseTestTick || (hiddenProbe && std::getenv("TC3_QA_INPUT")))')
    s=edit(s,'m_eeScheduler->setPaused(true);','m_eeScheduler->setPaused(true);tc3PauseLink(true);')
    s=edit(s,'m_eeScheduler->setPaused(false);','tc3PauseLink(false);m_eeScheduler->setPaused(false);')
    s=edit(s,'if (m_eeScheduler->paused())','if (m_eeScheduler->paused() || tc3LinkParked())')
    s=edit(s,'            if(flushPeerInput)continue;', '''            if(testing && rawMode)releaseGun=true;
            if(releaseGun && !testing && rawMode){
                // Firing to close the test must not spend a round on Resume.
                if(!(device.held&1u))releaseGun=false;
                device.held&=~1u;device.pressed&=~1u;
            }
            if(flushPeerInput)continue;''')
    inp=(link/'input_test.inl').read_text()
    inp=edit(inp,'if(!m_eeScheduler->paused())','if(!m_eeScheduler->paused() && !tc3LinkParked())')
    inp=edit(inp,'const bool qaDual=pauseTestTick', '''if(qaInput && !waiting && testFrames==42){
                    int dwell=vpn3::setting("TC3_QA_DWELL",0,0,45);
                    if(dwell){
                        std::fprintf(stderr,"[TC3 input test] hold %d s\\n",dwell);
                        WaitTime(double(dwell));
                        pauseStarted+=std::chrono::seconds(dwell);
                    }
                }
                const bool qaDual=pauseTestTick''')
    inp=edit(inp,'if(!cursorHidden){HideCursor();','if(arcadePlay && !cursorHidden){HideCursor();')
    inp=edit(inp,'SetMouseCursor(MOUSE_CURSOR_ARROW);','if(arcadePlay)SetMouseCursor(MOUSE_CURSOR_ARROW);')
    inp=edit(inp,'d.wide=pauseSettings.arcadeSafe!=0;','d.wide=vpn3::setting("TC3_WIDE",0,0,1)!=0 || vpn3::selectedAspect()>1.5;')
    inp=edit(inp,'if(layout)peerSight.load(pauseSettings);','''if(layout){
                        peerSight.load(pauseSettings);
                        peerSight.style=pauseSettings.p2Sight;
                        peerSight.size=pauseSettings.sightSize[1];
                        peerSight.thickness=pauseSettings.sightThickness[1];
                        peerSight.dx=vpn3::setting("TC3_DX2",0,-64,64);
                        peerSight.dy=vpn3::setting("TC3_DY2",0,-64,64);
                    }''')
    inp=edit(inp,'                auto sample=[&]',(dev/'gun_test.inl').read_text()+'                auto sample=[&]')
    inp=edit(inp,'if(rawMode==3)p={vpn3::framePoint(view.x,view.width,device.x),vpn3::framePoint(view.y,view.height,device.y)};',
       'if(rawMode==1 || rawMode==3)p=tc3gun::cursor({device.x,device.y},rawMode,view,sw,sh,layout?tc3gun::Transform{}:guide.transform);')
    inp=edit(inp,'const auto aim=tc4wide::sample(p,view,{crt.warpX/1000.,crt.warpY/1000.},offset,d.wide);',
        'const auto aim=vpn3::sample_aim(p,{1.,1.},view,0.,{crt.warpX/1000.,crt.warpY/1000.},offset);')
    inp=edit(inp,'if(d.active && p.x>=0','if(guide.step<0 && d.active && p.x>=0')
    inp=edit(inp,'tc4testpoll(GetWindowHandle()', 'if(!hiddenProbe)tc4testpoll(GetWindowHandle()')
    inp=edit(inp,'const char type=layout', '''if(qaInput){
                            sampleInput.active=true;
                            sampleInput.x=i?.7:.3;sampleInput.y=.5;
                            if(testFrames==10+i*3 || (i && testFrames==22))sampleInput.pressed=1;
                            if(testFrames==25)sampleInput.pressed=i?10:4;
                        }
                        const char type=layout''')
    inp=edit(inp,'if((focused && IsKeyPressed(KEY_ESCAPE))','if((qaInput && testFrames==55 && !waiting) || (focused && IsKeyPressed(KEY_ESCAPE))')
    inp=edit(inp,'if(qaDual)pauseTestStep=1;', 'if(qaDual)pauseTestStep=1;\n                        guide.cancel();')
    inp=edit(inp,'if((qaDual || (std::getenv("TC4_LINK_WINDOW_TEST") && std::getenv("TC4_TEST_INPUT_CAPTURE"))) && testFrames==32){',
        '''if((qaInput && (testFrames==32 || (gunMode && testFrames==10))) || (qaDual && testFrames==32)){''')
    inp=edit(inp,'ExportImage(image,"input-test.png");',r'''auto path=std::filesystem::path(std::getenv("VPN3_CAPTURE_DIR"))/(testFrames==10?"calibrate.png":"input-test.png");
                        ExportImage(image,path.string().c_str());''')
    inp=edit(inp,'d.held=held;',"""// Shooting in cover cycles the weapon in TC3.
                    if((edges&1) && (bool(held&2)==pauseSettings.pedalHide))edges|=128;
                    d.held=held;""")
    inp=inp.replace('[TC4 input test]','[TC3 input test]')
    s=edit(s,'#include "../../../tc4-link/input_test.inl"',inp)
    return s

def screen(s):
    s='#include "'+(dev/'gun_display.h').as_posix()+'"\n'+s
    s=edit(s,'        auto gyroCard=[&]',(dev/'gun_draw.inl').read_text()+'        auto gyroCard=[&]')
    s=edit(s,'        label(84,20,23,white,"INPUT TEST");',r'''        label(84,20,23,white,"INPUT TEST");
        if(gun.gun || gun.outputs){
            draw->AddRectFilled(at(12,82),at(W-12,112),panel,5*s);
            const char* text=gun.text[0]?gun.text:gun.gun?
                (gun.calibrated?"Calibrated    /    F7 redo    F8 reset":"F7 or hold pedal 1.5 s to calibrate"):"Cabinet outputs";
            label(24,88,16,gun.calibrated?teal:white,text,0,W*.66f);
            label(W-24,88,16,gold,gun.outputs?"F9   Test recoil":"Recoil off",1);
        }''')
    s=s.replace('16:9   Arcade Safe 2','16:9   Wide')
    s=s.replace('Two Sinden light guns   /   Per-window borders','Two Sinden guns   /   Shared test border')
    s=s.replace('Test local co-op controls without leaving Solo.', 'Preview both devices here. Calibrate in each play window.')
    s=s.replace('The current game will end. Your settings will be saved.', 'The current game will end.')
    s=s.replace('label(84,48,16,dim,d.source);','label(84,48,16,dim,d.source,0,W*.30f);')
    s=s.replace('d.showMouse?"Mouse":"Aim"','gun.gun?"Gun":d.showMouse?"Mouse":"Aim"')

    return s
