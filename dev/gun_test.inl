                const bool qaInput=hiddenProbe && std::getenv("TC3_QA_INPUT");
                const bool gunMode=!layout && (rawMode==1 || rawMode==3);
                const int side=pauseSettings.secondCabinet?1:0;
                auto& guide=gunProfile;
                if(opening){guide.cancel();lastKick=now-std::chrono::seconds(1);}
                if(qaInput && gunMode){
                    // Two different simulated absolute devices. Exercise the
                    // same sample, fit, save, sight and JVS paths as live input.
                    device.active=true;
                    device.setup=0;
                    const int n=std::clamp((int(testFrames)-7)/5,0,4);
                    const auto ideal=tc3gun::goal(n,rawMode,view,sw,sh);
                    device.x=ideal.x*(side?.91:.94)+(side?.07:.02);
                    device.y=ideal.y*(side?.95:.90)+(side?.01:.06);
                    if(testFrames>=7 && testFrames<=27 && (testFrames-7)%5==0){
                        device.physical=device.rawPressed=device.pressed=device.held=1;
                    }
                    if(testFrames==30)device.pressed=device.held=14;
                }
                if(gunMode && !device.setup){
                    guide.tick(std::min(.1,dt),device.active && (device.held&2));
                    if((focused && IsKeyPressed(KEY_F7)) || (qaInput && testFrames==3))guide.begin();
                    if(focused && IsKeyPressed(KEY_F8))guide.reset();
                    if(!(device.held&1))guide.armed=true;
                    if(guide.step>=0 && device.active && guide.armed && (device.pressed&1)){
                        guide.armed=false;
                        guide.capture({device.x,device.y},tc3gun::goal(guide.step,rawMode,view,sw,sh));
                        if(guide.step<0)std::fprintf(stderr,"[TC3 gun] P%d %s scale=%.4f,%.4f offset=%.4f,%.4f\n",
                            side+1,guide.message,guide.transform.sx,guide.transform.sy,guide.transform.dx,guide.transform.dy);
                    }
                }else if(!device.active || device.setup)guide.cancel();
                // Only an explicit test request can send a pulse while paused.
                // The normal shot detector uses spent ammo on the guest thread.
                if(!layout && pauseSettings.cabinetOutputs){
                    const bool pulse=guide.step<0 && now-lastKick>=std::chrono::milliseconds(500) &&
                        ((!hiddenProbe && focused && IsKeyPressed(KEY_F9)) || (qaInput && testFrames==35));
                    const bool local=std::getenv("TC4_LINK_LOCAL")!=nullptr;
                    if(pulse){
                        lastKick=now;
                        if(local && side)tc4ShotEvent(true);
                        else vpn3::cabinetShots[side].fetch_add(1);
                        guide.say("Recoil pulse requested");
                        std::fprintf(stderr,"[TC3 gun] P%d test pulse\n",side+1);
                    }
                    if(local && !side)vpn3::cabinetShots[1].store(tc4ShotEvent(false));
                }
                auto& prompt=tc3gun::prompt;
                prompt={gunMode,pauseSettings.cabinetOutputs,guide.saved,guide.step};
                if(guide.step>=0){
                    auto target=tc3gun::targets[guide.step];
                    prompt.x=float(target.x);prompt.y=float(target.y);
                }
                if(guide.notice>0)prompt.text=guide.message;
