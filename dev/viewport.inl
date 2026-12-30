namespace tc3view {
    // Preserve the five TC4 profile indices. The two preview output sizes
    // are Solo-only, using a 3x or 4x GS raster.
    inline constexpr std::array<vpn3::Resolution,7> resolutions{{
        vpn3::resolutions[0],vpn3::resolutions[1],vpn3::resolutions[2],vpn3::resolutions[3],vpn3::resolutions[4],
        {"uw1080","2560x1080",2560,1080,3},{"uw1440","3440x1440",3440,1440,4}
    }};
    const vpn3::Resolution& selectedResolution(){
        if(const auto id=std::getenv("VPN3_RESOLUTION")){
            for(unsigned i=0;i<resolutions.size();i++)if(resolutions[i].id==id)
                return i>=5 && std::getenv("TC4_LINK_ID") ? resolutions[2] : resolutions[i];
        }
        return resolutions[1];
    }
    std::atomic<int> mode{0};
    std::atomic<float> ratio{16.f/9.f};
    void configure(int setting,int resolution){
        float aspect=16.f/9.f;
        if(setting==2 && !std::getenv("TC4_LINK_ID"))
            aspect=resolution==6 ? 3440.f/1440.f : 2560.f/1080.f;
        ratio.store(aspect);
        mode.store(setting);
    }
}
extern "C" float tc3DisplayAspect(){return tc3view::ratio.load();}
extern "C" float tc3ScreenScale(){return (4.f/3.f)/tc3DisplayAspect();}
