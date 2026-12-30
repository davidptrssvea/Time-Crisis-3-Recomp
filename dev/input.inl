    static const char *test=std::getenv("TC3_TEST");
    const char *card=std::getenv("TC3_SET");
    const unsigned delta=card && !std::strcmp(card,"TST1") ? 0x2b00 : card && !std::strcmp(card,"TST3") ? 0xc00 : 0;
    tc4wide::tick.store(frame);
    const bool expand=tc3view::mode.load()!=0;
    if(rdram){
        const unsigned flags=readVpn3Word(rdram,0x1df5674-delta);
        const unsigned ptr=readVpn3Word(rdram,0x187d960-delta);
        const unsigned raw=ptr>=0x100000 && ptr<=0x1fffffc ? readVpn3Word(rdram,ptr) : 0;
        tc3MixScene(raw,delta);
        // TST1 shifts the main scenes by one. The 70b2f/30 pair has the
        // same IDs on every card. 70b31/32 are already the results transition.
        const unsigned scene=raw+(delta==0x2b00 && raw>=0x71000);
        // Both views have a live camera before their input flag is set.
        const bool level=(scene>=0x710a7 && scene<=0x711b5) ||
                         (scene>=0x71ca9 && scene<=0x71cac) ||
                         scene==0x720cc || scene==0x720cd || scene==0x70b2f || scene==0x70b30;
        const bool on=expand && !(flags&0x4000) && ((flags&0x100) || (level && (flags&4)));
        tc3Continue.store(on && (flags&0x8000));
        if(tc4wide::active.load()!=on){
            tc4wide::setActive(on);
            vpn3::lightgunAspectWidth().store(on?16:4);
            std::fprintf(stderr,"[TC3 wide] tick=%llu scene=%x state=%x active=%d\n",(unsigned long long)frame,scene,flags,int(on));
        }
    }
    if(rdram){
        const int request=chapterRequest.exchange(0);
        const int status=tc3Chapter(m_memory.getRDRAM(),unsigned(frame),delta,request);
        chapterStatus.store(status);
        if(status>0 && chapterCurtain.load()==status)chapterSettled.store(true);
    }
    const bool qa=test && std::getenv("VPN3_HIDDEN_PROBE");
    if(rdram){
        tc3op::apply(m_memory.getRDRAM(),delta,frame,qa);
        if(qa)tc3op::report(rdram,delta,frame);
    }
    if(qa && tc4Service()){
        uint16_t bits=0;
        if(auto cmd=std::getenv("TC3_QA_MENU")){
            auto n=frame>=640?(frame-640)/40:~0ull;
            if(n<std::strlen(cmd) && frame%40<12)
                bits=tc4ServiceKeys(cmd[n]=='U',cmd[n]=='D',cmd[n]=='E');
        }
        ps2x::iop::ArcadeGun gun{bits,0,0};
        tc4PublishGun(gun);
        m_iopSubsystem->setArcadeControls({gun},0);
        return;
    }
    const bool training=qa && std::getenv("TC3_ROUTE") && std::getenv("TC3_PRACTICE") &&
        frame>std::strtoull(test,nullptr,0)+780;
    const bool refill=training || tc4PracticeAmmo.load();
    const bool lives=tc4Practice.load();
    if(rdram){
        static const bool local=std::getenv("TC4_LINK_LOCAL")!=nullptr;
        static const unsigned seat=std::getenv("TC4_LINK_SIDE") && *std::getenv("TC4_LINK_SIDE")=='2';
        static unsigned previousSlot=4,previousAmmo=0;
        unsigned sample=0;
        bool shot=false;
        // Run only on the emulation thread and identify TC3's live P1 object
        // using both references. Never revive a player after a lost credit.
        auto read32=[&](unsigned at){unsigned v;std::memcpy(&v,rdram+at,4);return v;};
        auto write32=[&](unsigned at,unsigned v){std::memcpy(m_memory.getRDRAM()+at,&v,4);};
        bool live=false;
        const unsigned p=0x187d010-delta;
        if(read32(0x187ce9c-delta)==p && read32(p+84)==0x187ce78-delta &&
           read32(p+32)<4 && read32(p+36)<=9){
            const unsigned active=read32(0x1df5674-delta);
            const unsigned slot=read32(p+32);
            const unsigned ammo=read32(p+36+4*slot);
            const unsigned hp=read32(0x187cec0-delta);
            live=(active&0xc100)==0x100 && hp>=1 && hp<=9 && !tc4Service();
            // The local character is first in both perspectives. Only a
            // committed shot reduces the magazine by one in the same slot.
            if((active&0x100) && hp<=9){
                sample=vpn3::cabinetSample(slot,ammo,hp);
                shot=sample && hp && previousSlot==slot && previousAmmo==ammo+1;
            }
            // Keep the current counter only while normal play is counting
            // down. Let chapter changes, bonuses and end-of-area skips through.
            static unsigned lastTime=0;
            const bool probe=qa && std::getenv("TC3_QA_TIMER") && !std::getenv("TC4_LINK_ID");
            if(probe)tc3Timer(frame>=1680 && frame<2400);
            unsigned clock=read32(0x187cec4-delta);
            if(live && tc3HoldTime.load() && clock>0 && lastTime>clock && lastTime-clock<=30 && lastTime<=99*300){
                clock=lastTime;
                write32(0x187cec4-delta,clock);
            }
            lastTime=live ? clock : 0;
            if(probe && live && frame%60==0)std::fprintf(stderr,"[timer] tick=%llu hold=%d time=%u\n",(unsigned long long)frame,int(tc3HoldTime.load()),clock);
            constexpr unsigned stocks[]={9,50,30,3};
            if(refill)for(unsigned j=0;j<4;j++)
                if(read32(p+36+4*j)<stocks[j])write32(p+36+4*j,stocks[j]);
            const unsigned full=tc3op::life(rdram,delta);
            if(lives && hp>0 && full<=9 && hp<full){
                write32(0x187cec0-delta,full);
                if(qa)std::fprintf(stderr,"[TC3 practice] restored %u to %u at %llu\n",hp,full,(unsigned long long)frame);
            }
            previousSlot=sample ? slot : 4;
            previousAmmo=read32(p+36+4*slot);
        }else previousSlot=4;
        tc4Playing.store(live);
        if(!live)tc4NextWeapon.store(false);
        if(shot){
            vpn3::cabinetShots[seat].fetch_add(1,std::memory_order_relaxed);
            if(qa)std::fprintf(stderr,"[shot] P%u tick=%llu slot=%u remaining=%u\n",seat+1,(unsigned long long)frame,previousSlot,sample&1023);
        }
        vpn3::telemetry[seat].store(sample);
        if(local){
            // Both boards drive the first JVS lamp on their respective I/O boards.
            const unsigned lamp=(vpn3::cabinetJvsOutputs.load() & 0x40u)?0x80000000u:0;
            const auto theirs=tc4PeerTelemetry(sample|lamp);
            const auto otherShots=tc4ShotEvent(shot);
            if(!seat){
                vpn3::telemetry[1].store(theirs&0x7fffffffu);
                tc3PeerLamp.store((theirs>>31)!=0);
                vpn3::cabinetShots[1].store(otherShots);
            }
        }
    }
    if (test && std::getenv("VPN3_HIDDEN_PROBE")) {
        const auto first=std::strtoull(test,nullptr,0);
        static unsigned paid=0;
        unsigned coins=0;
        if(frame>=first+paid*12 && paid<2){coins=1;++paid;}
        const unsigned age=frame<first?0:unsigned(frame-first);
        bool start=(age>=45 && age<61);
        bool fire=age>110 && (age<315 || !std::getenv("TC3_ONCE")) && age%42<8;
        bool pedal=age>210 && age%220<160;
        auto get=[](const char *name,int def){const auto v=std::getenv(name);return v?std::strtoul(v,nullptr,0):unsigned(def);};
        uint16_t buttons=uint16_t((start?get("TC3_START",128):0)|(fire?get("TC3_SHOOT",1):0)|(pedal?get("TC3_PEDAL",4096):0));
        ps2x::iop::ArcadeGun gun{buttons,uint16_t(get("TC3_X",655)),uint16_t(get("TC3_Y",77))};
        if(std::getenv("TC3_ROUTE") && age>780 && rdram){
            auto word=[&](unsigned a){uint32_t x=0;if(a<0x1fffffc)std::memcpy(&x,rdram+a,4);return x;};
            const unsigned scene=word(word((0x187d960-delta)));
            const unsigned t=age-780;
            unsigned weapon=word((0x187d030-delta));
            const unsigned player=word((0x187ce9c-delta));
            const bool hasGun=player==(0x187d010-delta) && word((0x187d064-delta))==(0x187ce78-delta) && weapon<4 && word((0x187d034-delta))<=9;
            static unsigned last=0,from=0;
            static const bool checkAudio=std::getenv("TC3_AUDIO_CHECK")!=nullptr;
            if(checkAudio && (frame%300==0 || scene!=last))
                tc3AudioReport(frame,scene,word(tc3Gp-0x7a28),word(tc3Gp-0x7a2c),word(0x187cc70-delta),word(0x187cec4-delta));
            if(scene!=last){last=scene;from=t;}
            // These particular script entries are numbered one lower on TST1.
            const unsigned cue=scene+(delta==0x2b00);
            if((cue==0x711cb || cue==0x711eb || cue==0x71206 || cue==0x71225) && (t-from==115 || t-from==300 || t-from==420))
                tc3Photo.store(true);
            if(cue==0x71225 && t-from>640 && std::getenv("TC3_STOP_END")) requestStop();
            static int fixedX=0,fixedY=0,want=3;
            if(t%60==0){
                auto f=std::fopen("build/aim.txt","r");
                if(f){int a,b,c;if(std::fscanf(f,"%d%d%d",&a,&b,&c)==3){fixedX=a;fixedY=b;want=c;}std::fclose(f);}
            }
            int x=320,y=212;
            if(hasGun){
                const bool practice=training;
                unsigned k=t/8;
                if(weapon==3){
                    static constexpr int xx[]={315,159,489,235,405,105,535,320,80,560,270,450,190};
                    static constexpr int yy[]={214,192,209,255,177,223,246,132,165,184,304,285,130};
                    k=(t/32)%13;x=xx[k];y=yy[k];
                }else{unsigned cell=(k*17)%55;x=45+(cell%11)*55;y=131+(cell/11)*46;}
                if(fixedX>0){x=fixedX;y=fixedY;}
                int selected=want;
                // The distant sentry behind the crates is above the grenade sweep.
                if(practice && !fixedX && cue==0x711ae && t-from>1100){
                    x=expand?346:354;y=100;selected=1;
                }
                pedal=practice ? int(weapon)==selected : t%98<70;
                fire=pedal ? t%8<4 : t%22>=10 && t%22<15;
                if(t%420==0)coins=1;
                start=t%180<15;
            }else{fire=t%18<6;pedal=false;start=t%80<15;}
            if(word((0x187cec0-delta))==0 && hasGun){x=140;y=220;fire=t%10<4;pedal=false;}
            gun={uint16_t((pedal?4096:0)|(fire?1:0)|(start?128:0)),uint16_t(510+(x-320)*1.6),uint16_t(125-(y-224)*0.57)};
            // Optional hidden test of a shot just inside the inner edge
            // of YES. Let the complete Continue animation play first.
            if(std::getenv("TC3_QA_CONTINUE")){
                static unsigned waiting=0;
                if(hasGun && !word(0x187cec0-delta)){
                    if(!waiting)waiting=t;
                    vpn3::Aim a{};
                    a.on_screen=true;
                    a.normalized={.38,.49};
                    gun=tc4Gun(a,t-waiting>850 && t%10<4,false,false,tc3Continue.load());
                }else waiting=0;
            }
            if(frame%240==0 || from==t)std::fprintf(stderr,"[route] %llu scene=%x age=%u hp=%u time=%u weapon=%u ammo=%u player=%x state=%x\n",(unsigned long long)frame,scene,t-from,word((0x187cec0-delta)),word((0x187cec4-delta))/300,weapon,word((0x187d034-delta)+4*weapon),player,word((0x1df5674-delta)));
        }
        if(std::getenv("TC3_QA_CONTROLS_TEST") && tc4Playing.load()){
            static unsigned elapsed=0;
            ++elapsed;
            const bool inverted=std::getenv("VPN3_PEDAL_HIDE") && *std::getenv("VPN3_PEDAL_HIDE")=='1';
            if(elapsed<=360){
                const bool down=elapsed>=160;
                gun.buttons=tc3Pedal(down,inverted,true,true)?4096:0;
                tc3RequestWeapon(elapsed==50 || elapsed==120 || elapsed==200 || elapsed==280);
                if(elapsed%10==0){
                    unsigned slot;std::memcpy(&slot,rdram+0x187d030-delta,4);
                    std::fprintf(stderr,"[controls] age=%u down=%d inverted=%d stand=%d weapon=%u\n",
                                 elapsed,int(down),int(inverted),int(gun.buttons==4096),slot);
                }
            }
        }
        if (frame%30==0 && rdram && frame>=300){
            auto u16=[&](unsigned a){uint16_t v=0;if(a<0x1fffffe)memcpy(&v,rdram+a,2);return v;};
            std::fprintf(stderr,"[TC3 input] t=%llu buttons=%04x xy=%d,%d\n",(unsigned long long)frame,buttons,short(u16((0x19266d0-delta))),short(u16((0x19266d2-delta))));
        }
        tc4PublishGun(gun);
        m_iopSubsystem->setArcadeControls({gun},tc3op::selection()>=100 || std::getenv("TC3_QA_NO_COINS")?0:coins);
    }
    return;

