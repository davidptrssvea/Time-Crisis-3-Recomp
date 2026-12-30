#pragma once
#include <filesystem>
#include <fstream>
#include <cmath>
#include <chrono>
#include <array>
#include <cstdlib>
#include <string>
#include <iomanip>

// Absolute devices report either a point on the client's desktop (Raw Input)
// or a point inside the optical border (Sinden). Never share those spaces.
namespace tc3gun {
using XY=vpn3::Point;
struct Transform {
    double sx=1,sy=1,dx=0,dy=0;
    XY apply(XY p)const{return {sx*p.x+dx,sy*p.y+dy};}
    bool valid()const{
        return sx>=.20 && sx<=4 && sy>=.20 && sy<=4 && std::abs(dx)<=2 && std::abs(dy)<=2;
    }
};
constexpr XY targets[]={{.13,.16},{.87,.16},{.87,.84},{.13,.84},{.5,.5}};
struct Guide {
    std::filesystem::path path;
    Transform transform{};
    bool saved=false;
    int step=-1;
    XY observed[5]{},expected[5]{};
    const char* message="";
    bool armed=false,resetPending=false;
    double hold=0,notice=0;
    void load(std::filesystem::path file){
        *this=Guide{};
        path=file;
        std::ifstream in(file);
        Transform t;
        std::string id,junk;
        if(in>>id>>t.sx>>t.sy>>t.dx>>t.dy && id=="TC3G1" && t.valid() && !(in>>junk)){
            transform=t;saved=true;
        }
    }
    void say(const char* text){message=text;notice=3;}
    bool store(Transform t){
        if(!t.valid() || path.empty())return false;
        std::error_code ec;
        std::filesystem::create_directories(path.parent_path(),ec);
        if(ec)return false;
        auto temp=path;
        temp+="."+std::to_string(std::chrono::steady_clock::now().time_since_epoch().count())+".tmp";
        std::ofstream out(temp,std::ios::trunc);
        out<<"TC3G1 "<<std::setprecision(16)<<t.sx<<" "<<t.sy<<" "<<t.dx<<" "<<t.dy<<"\n";
        out.close();
        if(out)std::filesystem::rename(temp,path,ec);
        if(!out || ec){
            std::filesystem::remove(temp,ec);return false;
        }
        transform=t;saved=true;return true;
    }
    void reset(){
        step=-1;
        if(!resetPending){resetPending=true;say("Press F8 again to reset this gun");return;}
        std::error_code ec;
        resetPending=false;
        if(!path.empty())std::filesystem::remove(path,ec);
        if(ec || path.empty()){say("Reset failed");return;}
        transform={};saved=false;say("Calibration cleared");
    }
    void begin(){step=0;armed=false;notice=0;resetPending=false;}
    void cancel(){step=-1;hold=0;resetPending=false;notice=0;}
    void tick(double elapsed,bool pedal){
        if((notice-=elapsed)<=0)resetPending=false;
        if(!pedal)hold=0;
        else if(step<0 && hold>=0 && (hold+=elapsed)>=1.5){begin();hold=-1;}
    }
    void capture(XY raw,XY goal){
        if(step<0 || step>=5)return;
        observed[step]=raw;expected[step]=goal;
        if(++step<5)return;
        step=-1;
        // Fit four points. The fifth is an independent validation, never
        // part of the fit. Reject bad order and stale reports before saving.
        auto fit=[&](double XY::*axis,double& scale,double& offset){
            double x=0,y=0,xx=0,xy=0;
            for(int i=0;i<4;i++){x+=observed[i].*axis;y+=expected[i].*axis;}
            x*=.25;y*=.25;
            for(int i=0;i<4;i++){
                double delta=observed[i].*axis-x;
                xx+=delta*delta;xy+=delta*(expected[i].*axis-y);
            }
            if(xx<.0004)return false;
            scale=xy/xx;offset=y-scale*x;
            return true;
        };
        Transform t;
        bool ok=fit(&XY::x,t.sx,t.dx) && fit(&XY::y,t.sy,t.dy) && t.valid();
        for(int i=0;i<5 && ok;i++){
            auto p=t.apply(observed[i]);
            ok=std::abs(p.x-expected[i].x)<=.06*std::abs(expected[1].x-expected[0].x)
            && std::abs(p.y-expected[i].y)<=.06*std::abs(expected[2].y-expected[0].y);
        }
        say(!ok?"Missed target    F7 to retry":store(t)?"Calibration saved":"Cannot save calibration");
    }
};
inline std::filesystem::path file(int raw,int side){
    const bool qa=std::getenv("VPN3_HIDDEN_PROBE")!=nullptr;
    auto dir=std::getenv(qa?"VPN3_CAPTURE_DIR":"TC3_GUN_DIR");
    if(qa && !dir)return {};
    auto root=dir?std::filesystem::path(dir):std::filesystem::path("gun-profiles");
    const auto* flags=std::getenv("TC4_GUN_AXES");
    const int axes=flags && *flags>='0' && *flags<='7'?*flags-'0':0;
    const auto* split=std::getenv("TC4_SPLIT_SCREEN");
    const char* layout=std::getenv("TC4_LINK_LOCAL")?
        (!split?"local":*split && std::string(split)=="fill"?"fill":"fit"):
        std::getenv("TC4_LINK_ID")?"lan":"solo";
    return root/("P"+std::to_string(side+1)+"-"+layout+(raw==3?"-sinden-":"-raw-")+std::to_string(axes)+".txt");
}
inline XY cursor(XY point,int raw,const vpn3::Viewport& view,double w,double h,Transform t){
    const auto p=t.apply(point);
    if(raw==3)return {vpn3::framePoint(view.x,view.width,p.x),vpn3::framePoint(view.y,view.height,p.y)};
    return {p.x*w,p.y*h};
}
inline XY goal(int step,int raw,const vpn3::Viewport& v,double w,double h){
    auto p=targets[step];
    return raw==3?p:XY{(v.x+v.width*p.x)/w,(v.y+v.height*p.y)/h};
}
}
