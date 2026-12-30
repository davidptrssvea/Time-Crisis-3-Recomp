        // Only change the primary view. Rebuild X from the vertical lens so
        // repeated culling and viewport passes never accumulate a scale.
        const unsigned site=source+lib;
        if((site==0x2016a8 || site==0x202ac0 || site==0x202858 || site==0x206310) && tc3IsWide()){
            const unsigned arg=getRegU32(ctx,4);
            if(site==0x206310 ? !arg : arg+delta==(site==0x202858?0x1dd0680:0x1dd0f80)){
                auto read=[&](unsigned a){float x;std::memcpy(&x,ram+a-delta,4);return x;};
                auto store=[&](unsigned a,float x){std::memcpy(ram+a-delta,&x,4);};
                const float f=-read(0x1dd1594);
                if(f>10.f && f<5000.f){
                    store(0x1dd1580,f*tc3ScreenScale());
                    store(0x1dd0f80,f*tc3ScreenScale());
                    store(0x1dd0680,read(0x1dd0694)*tc3ScreenScale());
                    if(site==0x206310)store(0x1dd0380,-f*tc3ScreenScale()/640.f);
                }
            }
        }
        // Inverse projection for the guest's gun rays. The original JVS
        // coordinates are still needed unchanged by the menus and reticle.
        if(target+lib==0x20a630 && tc3IsWide()){
            const unsigned shot=source+(tc3Set==1?0x190:tc3Set==3?0xa0:0);
            if(shot==0x15c498 || shot==0x15c5c8 || shot==0x15c628 ||
               shot==0x15c6b4 || shot==0x15c8d0 || shot==0x15c928 ||
               source==(tc3Set==1?0x10d974:0x10d904)){
                const unsigned p=getRegU32(ctx,5);
                // The System 246 thread stacks live in the upper half of 64 MiB.
                if(p>=0x100000 && p<=0x3fffff0){
                    float x;unsigned z;
                    std::memcpy(&x,ram+p,4);
                    std::memcpy(&z,ram+p+8,4);
                    if(z==0xc01a827au && x>=-1.5f && x<=1.5f){
                        const float original=x;
                        x/=tc3ScreenScale();
                        static const bool trace=std::getenv("VPN3_HIDDEN_PROBE") && std::getenv("TC3_ROUTE");
                        static unsigned reports=0;
                        if(trace && reports<32){
                            ++reports;
                            std::fprintf(stderr,"[TC3 ray] site=%x x=%.6f world=%.6f\n",source,original,x);
                        }
                        std::memcpy(ram+p,&x,4);
                    }
                }
            }
        }
        // Impact sprites have a separate screen-to-world transform.
        // Adjust the local X temporary after the cabinet mirror, leaving
        // the queued effect and shared link payload in cabinet coordinates.
        if(target+lib==0x209ee0 && source+(tc3Set==1?0x140:tc3Set==3?0xa0:0)==0x17b340 && tc3IsWide()){
            ctx->f[21]/=tc3ScreenScale();
        }
