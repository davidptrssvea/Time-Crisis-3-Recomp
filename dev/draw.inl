    static tc3edge::Gate gate;
    const auto submit=[this](GSHWDrawConfig& part){SubmitTC4Draw(part);};
    if(gate.open && gate.previous==0xd2bc745a && config.tex && config.rt &&
       config.verts && !config.ps.fst && !config.drawlist && !config.drawlist_bbox &&
       config.topology==GSHWDrawConfig::Topology::Triangle &&
       !config.vs.UseFixedExpandIndexBuffer() && !config.vs.UseVSExpandIndexBuffer()){
        const auto it=safeKeys.find(config.tex);
        const auto& v=config.cb_vs;
        auto pixel=[&](unsigned i){
            const float p=config.verts[i].XYZ.X*v.vertex_scale.x-v.vertex_offset.x;
            return int(std::floor((p+1.f)*config.rt->GetSize().x*.5f));
        };
        int lo[2],hi[2];
        if(it!=safeKeys.end() && it->second==0xdf51143a &&
           gate.panels(config.indices,config.nindices,config.nverts,pixel,lo,hi)){
            static const bool trace=std::getenv("VPN3_HIDDEN_PROBE") && std::getenv("TC3_QA_EDGE");
            if(trace)std::fprintf(stderr,"[TC3 divers] tick=%llu x=%d..%d next=%d..%d\n",
                (unsigned long long)tc4wide::tick.load(),lo[0],hi[0],lo[1],hi[1]);
            for(unsigned i=0;i<2;++i){
                auto d=config;
                d.drawarea.x=std::max(config.drawarea.x,lo[i]);
                d.drawarea.z=std::min(config.drawarea.z,hi[i]);
                if(i){d.indices+=config.nindices-3;d.nindices=3;}
                else d.nindices-=3;
                if(d.drawarea.x<d.drawarea.z && !gate.skip(d,submit)){
                    submit(d);
                    config.colclip_update_area=d.colclip_update_area;
                }
                if(!i)gate.finish();
            }
            return;
        }
    }
    if(gate.skip(config,submit))return;
    // TC3 uses fixed UVs and maximum Z for screen-space sprites. Leave
    // framebuffer copies, depth passes, untextured fades and the world alone.
    if(tc4wide::active.load(std::memory_order_relaxed) && config.ps.fst &&
       config.verts && config.nverts && config.verts[0].XYZ.Z==0xffffffffu &&
       config.tex && config.rt && config.tex->GetWidth()<=512 && config.tex->GetHeight()<=256){
        auto d=config;
        const float scale=std::max(1.f,std::round(config.rt->GetSize().x*config.cb_vs.vertex_scale.x*8.f));
        const auto& a=config.drawarea;
        // The two Continue backdrops are a single pair of full-width
        // strips from the same sheet as the selection marker. Keep their
        // original projection. The letters and buttons are separate draws.
        if(config.nverts==8 && config.tex->GetWidth()==128 && config.tex->GetHeight()==64){
            const auto key=safeKeys.find(config.tex);
            const auto* v=config.verts;
            if(key!=safeKeys.end() && key->second==0xef706d1fu &&
               v[1].XYZ.X-v[0].XYZ.X==640*16 && v[5].XYZ.X-v[4].XYZ.X==640*16 &&
               v[2].XYZ.Y-v[0].XYZ.Y==50*16 && v[6].XYZ.Y-v[4].XYZ.Y==50*16){
                // The atlas border is translucent for the first eight
                // source pixels. Push only that margin outside the scissor.
                GSVertex strips[8];
                std::copy_n(v,8,strips);
                for(unsigned i:{0u,2u,4u,6u})strips[i].XYZ.X-=12*16;
                d.verts=strips;
                SubmitTC4Draw(d);
                config.colclip_update_area=d.colclip_update_area;
                return;
            }
        }
        // Anchor the complete score and life groups, including the chain
        // counter. The bottom strip shares a draw with the selector and
        // lines up with ejected 3D cartridges, so keep that group together.
        const float factor=tc3ScreenScale();
        float shift=0;
        if(a.w<=50*scale && config.tex->GetWidth()<=128 && config.tex->GetHeight()<=128){
            if(a.z<=245*scale)shift=1.f-factor;
            else if(a.x>=465*scale)shift=factor-1.f;
        }
        d.cb_vs.vertex_scale.x*=factor;
        d.cb_vs.vertex_offset.x=d.cb_vs.vertex_offset.x*factor+shift;
        const float tx=(.5f*(1.f-factor-shift))*640.f*scale;
        d.drawarea.x=std::max(d.scissor.x,int(std::floor(factor*a.x+tx)));
        d.drawarea.z=std::min(d.scissor.z,int(std::ceil(factor*a.z+tx)));
        if(d.drawarea.x<d.drawarea.z){
            SubmitTC4Draw(d);
            config.colclip_update_area=d.colclip_update_area;
        }
        return;
    }
