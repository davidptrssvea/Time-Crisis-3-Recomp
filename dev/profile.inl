// Called from launch.inl before resolution, input and audio are cached.
namespace tc3profile {
    namespace fs=std::filesystem;
    using Values=std::map<std::string,std::string>;
    fs::path options,controls;
    bool local=false,qa=false,failed=false,second=false;
    std::string label;

    // One schema for both the environment allowlist and the pause-menu snapshot.
    // Always use the cabinet's primary crosshair, even for the right-hand window.
    Values snapshot(const KzgsPauseSettings& s,bool buttons) {
        Values v;
        if(!buttons){
            v["VPN3_HD_UI"]=std::to_string(s.hdUI);
            v["TC3_WIDE"]=std::to_string(s.arcadeSafe);
            v["VPN3_PEDAL_HIDE"]=std::to_string(s.pedalHide);
            v["VPN3_VOLUME_MUSIC"]=std::to_string(s.music);
            v["VPN3_VOLUME_VOICE"]=std::to_string(s.voice);
            v["VPN3_VOLUME_EFFECTS"]=std::to_string(s.effects);
            v["VPN3_VOLUME_MASTER"]=std::to_string(s.master);
            if(!local)v["VPN3_WINDOW_MODE"]=std::to_string(s.windowMode);
            v["VPN3_RESOLUTION"]=vpn3::resolutions[s.resolution].id;
            v["VPN3_CRT"]=vpn3::crtProfiles[s.crt].id;
            v["VPN3_VSYNC"]=std::to_string(s.vsync);
            v["VPN3_SHOW_FPS"]=std::to_string(s.showFps);
            v["VPN3_SHARPNESS"]=std::to_string(s.sharpness);
            v["VPN3_AA"]=s.fxaa?"fxaa":"off";
            v["VPN3_AF"]=std::to_string(s.af);
            v["VPN3_SINDEN_BORDER"]=std::to_string(s.border);
            v["VPN3_SENSITIVITY"]=std::to_string(s.sensitivity[s.secondCabinet]);
            v["VPN3_SIGHT"]=vpn3::sights[s.sight];
            v["VPN3_SIGHT_SIZE"]=std::to_string(s.sightSize[0]);
            v["VPN3_SIGHT_THICKNESS"]=std::to_string(s.sightThickness[0]);
            v["VPN3_MOUSE_AIM_OFFSET_X"]=std::to_string(s.mouseAimOffsetX);
            v["VPN3_MOUSE_AIM_OFFSET_Y"]=std::to_string(s.mouseAimOffsetY);
            return v;
        }
        const auto& mouse=s.keyboardOnly?s.extraBindings:s.bindings;
        const auto& keys=s.keyboardOnly?s.bindings:s.extraBindings;
        for(int i=0;i<vpn3::ControlCount;++i){
            auto id=vpn3::controlBindings[i].environment;
            if(i<vpn3::AimLeft)v[id]=std::to_string(mouse[i]);
            v[std::string("VPN3_KEYS_")+(id+10)]=std::to_string(keys[i]);
        }
        for(int i=0;i<vpn3::PadActionCount;++i){
            std::string id=vpn3::padBindings[i].environment;
            if(!s.secondCabinet)id[6]='1';
            v[id]=std::to_string(s.activePad()[i]);
        }
        return v;
    }
    bool valid(const std::string& k,const std::string& x){
        if(k=="TC3_WIDE")return x=="0" || x=="1" || (x=="2" && !std::getenv("TC4_LINK_ID"));
        if(k=="VPN3_RESOLUTION"){
            for(auto& r:vpn3::resolutions)if(x==r.id)return true;
            return false;
        }
        if(k=="VPN3_CRT"){
            for(auto& c:vpn3::crtProfiles)if(x==c.id)return true;
            return false;
        }
        if(k=="VPN3_SIGHT")return std::find(vpn3::sights.begin(),vpn3::sights.end(),x)!=vpn3::sights.end();
        if(k=="VPN3_AA")return x=="off" || x=="fxaa";
        int n=0;
        auto r=std::from_chars(x.data(),x.data()+x.size(),n);
        if(r.ec!=std::errc{} || r.ptr!=x.data()+x.size())return false;
        if(k.starts_with("VPN3_VOLUME_"))return n>=0 && n<=100;
        if(k=="VPN3_WINDOW_MODE")return n>=0 && n<=2;
        if(k=="VPN3_SHARPNESS")return n>=0 && n<=100;
        if(k=="VPN3_AF")return n==0 || n==2 || n==4 || n==8 || n==16;
        if(k=="VPN3_SINDEN_BORDER")return n>=0 && n<=150 && n%50==0;
        if(k=="VPN3_SENSITIVITY")return n>=10 && n<=300;
        if(k=="VPN3_SIGHT_SIZE")return n>=50 && n<=vpn3::maxSightSize;
        if(k=="VPN3_SIGHT_THICKNESS")return n>=50 && n<=vpn3::maxSightThickness;
        if(k.starts_with("VPN3_MOUSE_AIM_"))return n>=-64 && n<=64;
        if(k=="VPN3_PEDAL_HIDE")return n==0 || n==1;
        if(x=="0" && k.ends_with("_NEXT_WEAPON"))return true;
        if(k.starts_with("VPN3_BIND_"))return vpn3::validBinding(n);
        if(k.starts_with("VPN3_KEYS_"))return n>0 && vpn3::validBinding(n);
        if(k.starts_with("VPN3_P"))return n>=0 && n<vpn3::padButtonCount && n!=14;
        return n==0 || n==1;
    }
    bool read(const fs::path& path,const Values& schema,Values& data){
        std::error_code ec;
        if(!fs::exists(path,ec))return !ec;
        if(fs::file_size(path,ec)>16384 || ec)return false;
        std::ifstream in(path);
        if(!in)return false;
        std::string line;
        while(std::getline(in,line)){
            auto i=line.find('=');
            if(i==line.npos)continue;
            auto k=line.substr(0,i),x=line.substr(i+1);
            // Only old pause profiles could store >100. Preserve those
            // levels to the nearest step. Ordinary percentages stay intact.
            if(k=="VPN3_VOLUME_MASTER"){
                int n=0;
                auto r=std::from_chars(x.data(),x.data()+x.size(),n);
                if(r.ec==std::errc{} && r.ptr==x.data()+x.size() && n>100 && n<=400)
                    x=std::to_string(std::min(100,(n*10+14)/29));
            }
            if(schema.count(k) && valid(k,x))data[k]=x;
        }
        return in.eof() && !in.bad();
    }
    void open(fs::path home,unsigned card){
        // The operator's one-off TEST session is isolated from Solo preferences.
        if(std::getenv("TC4_OPERATOR_TEST") && !std::getenv("TC4_LINK_ID"))return;
        if(std::getenv("VPN3_HIDDEN_PROBE")){
            auto id=std::getenv("TC3_QA_PROFILE");
            if(!id || !*id || std::strspn(id,"abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789")!=std::strlen(id))return;
            home=home/"qa"/id;
            qa=true;
        }
        const auto board="TST"+std::to_string(card);
        // A launcher or LAN host selection takes priority over shortcut defaults.
        const auto ruleKey="arcade."+board+"=",languageKey="language."+board+"=";
        if(!std::getenv("TC3_ARCADE") || !std::getenv("TC3_LANGUAGE") || !std::getenv("TC3_SOLO_P2")){
            std::ifstream in(home/"tc3-settings.ini");
            std::string line;
            while(std::getline(in,line)){
                if(line=="solo_side=2" && !std::getenv("TC3_SOLO_P2") && !std::getenv("TC4_LINK_ID"))
                    _putenv_s("TC3_SOLO_P2","1");
                if(line.starts_with(ruleKey) && line.size()==ruleKey.size()+3 && !std::getenv("TC3_ARCADE"))
                    _putenv_s("TC3_ARCADE",line.c_str()+ruleKey.size());
                if(line.starts_with(languageKey) && line.size()==languageKey.size()+1 && !std::getenv("TC3_LANGUAGE"))
                    _putenv_s("TC3_LANGUAGE",line.c_str()+languageKey.size());
            }
        }
        const auto base=home/"profiles"/board;
        const auto side=std::getenv("TC4_LINK_SIDE");
        second=side && *side=='2';
        local=side && std::getenv("TC4_LINK_LOCAL");
        const auto seat=second?"P2":"P1";
        const auto folder=side ? base/(local?"local":"lan")/seat : base/"solo";
        label=board+(side?(local?"   /   Local ":"   /   LAN "):"   /   Solo")+(side?seat:"");
        options=folder/"settings.ini";
        controls=(!side || (local && !second))?base/"controls-P1.ini":folder/"controls.ini";
        _putenv_s("TC3_PROFILE_NAME",label.c_str());
        KzgsPauseSettings schema;
        if(!side){
            // Input Test can preview local P2 from Solo.
            schema.secondCabinet=true;
            const auto peer=base/"local"/"P2";
            Values data;
            read(peer/"settings.ini",snapshot(schema,false),data);
            read(peer/"controls.ini",snapshot(schema,true),data);
            for(const auto& [key,value]:data){
                auto set=[&](const std::string& k){_putenv_s(k.c_str(),value.c_str());};
                if(key.starts_with("VPN3_KEYS_"))set("TC3_P2_"+key.substr(10));
                else if(key.starts_with("VPN3_BIND_"))set("TC3_MOUSE2_"+key.substr(10));
                else if(key.starts_with("VPN3_P2_"))set(key);
                else if(key=="VPN3_SENSITIVITY")set("TC3_SENS2");
                else if(key=="VPN3_MOUSE_AIM_OFFSET_X")set("TC3_DX2");
                else if(key=="VPN3_MOUSE_AIM_OFFSET_Y")set("TC3_DY2");
                else if(key.starts_with("VPN3_SIGHT"))set("VPN3_P2_"+key.substr(5));
            }
        }
        schema.secondCabinet=second;
        for(bool b:{false,true}){
            Values data;
            if(!read(b?controls:options,snapshot(schema,b),data)){failed=true;continue;}
            for(const auto& [key,value]:data)_putenv_s(key.c_str(),value.c_str());
        }
    }
    bool merge(const fs::path& path,bool buttons,const KzgsPauseSettings& before,const KzgsPauseSettings& after){
        auto old=snapshot(before,buttons),now=snapshot(after,buttons);
        if(old==now)return true;
        Values data;
        if(!read(path,now,data))return false;
        // A mapping bank must reload as a complete unit to preserve uniqueness.
        auto bank=[](const std::string& key){
            return key.starts_with("VPN3_KEYS_")?1:key.starts_with("VPN3_BIND_")?2:3;
        };
        for(const auto& [key,value]:now){
            if(old[key]==value)continue;
            if(!buttons)data[key]=value;
            else for(const auto& [name,x]:now)
                if(bank(name)==bank(key))data[name]=x;
        }
        std::error_code ec;
        fs::create_directories(path.parent_path(),ec);
        if(ec)return false;
        auto tmp=path;
        tmp+="."+std::to_string(std::chrono::steady_clock::now().time_since_epoch().count())+".tmp";
        std::ofstream out(tmp,std::ios::trunc);
        if(!out)return false;
        for(const auto& [k,x]:data)out<<k<<'='<<x<<'\n';
        out.close();
        if(out){fs::rename(tmp,path,ec);if(!ec)return true;}
        fs::remove(tmp,ec);
        return false;
    }
    bool save(const KzgsPauseSettings& before,const KzgsPauseSettings& after){
        if(options.empty())return true;
        bool ok=merge(options,false,before,after);
        ok=merge(controls,true,before,after) && ok;
        failed=!ok;
        if(!ok || qa)std::fprintf(stderr,"[TC3 profile] %s save=%d\n",label.c_str(),int(ok));
        return ok;
    }
    void report(const KzgsPauseSettings& s){
        if(!qa)return;
        std::fprintf(stderr,"[TC3 profile] %s loaded",label.c_str());
        for(bool b:{false,true})for(const auto& [key,value]:snapshot(s,b))
            std::fprintf(stderr," %s=%s",key.c_str(),value.c_str());
        std::fprintf(stderr,"\n");
    }
}
extern "C" void tc3ProfileInit(const wchar_t* root,unsigned card){tc3profile::open(root,card);}
