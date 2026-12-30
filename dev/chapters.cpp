// TC3's campaign is a script interpreted by the game. Work only on its
// RAM copy, on the emulation thread. All addresses below are TST2 offsets.
#include <algorithm>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <utility>
#include <vector>

extern "C" bool tc3SoloRight();
namespace {
struct Area { unsigned entry, next, part, scene; };
constexpr Area areas[]={
    {0x2ce3e0,0x7125e,0x0,0x710ad}, {0x2ce4c4,0x71262,0x1,0x710cb},
    {0x2ce630,0x71266,0x3,0x710e5}, {0x2ce790,0x7126c,0x6,0x720cc},
    {0x2ce874,0x71270,0x7,0x71111}, {0x2ce958,0x71272,0x8,0x7113b},
    {0x2ceb40,0x7127a,0xc,0x71161}, {0x2cecec,0x71280,0xf,0x7118e},
    {0x2cedd0,0x71284,0x10,0x711a0},{0x2cedd0,0x71284,0x10,0x711aa}
};
int selection(){
    if(auto p=std::getenv("TC3_CHAPTER")){
        char *end=nullptr;
        long value=std::strtol(p,&end,10);
        return !*end && value>=1 && value<=10 ? int(value) : 0;
    }
    if(std::getenv("VPN3_HIDDEN_PROBE")){
        if(auto p=std::getenv("TC3_STAGE")){
            if(!std::strcmp(p,"2"))return 4;
            if(!std::strcmp(p,"3"))return 7;
        }
    }
    return 0;
}
struct Session {
    bool initialized=false;
    int changing=0, pending=0;
    std::vector<std::pair<unsigned,unsigned>> undo;
};
}

extern "C" int tc3Chapter(unsigned char* ram,unsigned frame,unsigned delta,int request){
    static Session s;
    static const bool qa=std::getenv("VPN3_HIDDEN_PROBE") && std::getenv("TC3_QA_PLAN");
    static const bool peer=std::getenv("TC4_LINK_SIDE") && *std::getenv("TC4_LINK_SIDE")=='2';
    static const unsigned side=peer || tc3SoloRight();
    const unsigned early=delta==0x2b00;
    const unsigned bias=early?0x27a8:delta?0xa00:0;
    const unsigned cameras=bias+128*early;
    auto read=[&](unsigned at){unsigned v;std::memcpy(&v,ram+at,4);return v;};
    auto put=[&](unsigned at,unsigned v){std::memcpy(ram+at,&v,4);};
    auto patch=[&](unsigned at,unsigned v){s.undo.emplace_back(at,read(at));put(at,v);};
    auto jump=[&](unsigned at,unsigned to){patch(at-bias,0xf18u|((to-at-4u)<<14));};
    auto restore=[&](){
        while(!s.undo.empty()){
            const auto [at,old]=s.undo.back();
            put(at,old);
            s.undo.pop_back();
        }
    };
    auto prepare=[&](int c,bool start){
        auto [entry,next,part,scene]=areas[c-1];
        const unsigned stage=std::min(3,1+(c-1)/3), area=1+(std::min(c,9)-1)%3;
        const unsigned group=0x80fe0+std::min(c,9)-1+(stage==3)-early;
        // The last fight shares the Stage 3 Area 3 models and campaign task.
        // The lead-in at 711aa creates the aircraft and its attack sequence
        // used by 711ac. Entering the second camera directly strands the fight.
        if(c==10)for(unsigned j=0;j<2;++j)patch(0x2d20c4+0x44*j-cameras,scene+j-early);
        next-=early;
        if(start){
            if(c==1){
                // Bypass the opening film by entering the pre-combat camera pair.
                jump(0x2ce35c,0x2ce36c);
                jump(0x2ce37c,0x2ce38c);
                for(unsigned j=0;j<4;++j)patch(0x2c9450+4*j-bias,0x71254+(j&1)-early);
            }
            if(stage>1){
                jump(0x2ce140,stage==2?0x2ce1d4:0x2ce28c);
                jump(0x2ce320,stage==2?0x2ce6e4:0x2cea94);
                for(unsigned j=0;j<4;++j)patch(0x2c9450+4*j-bias,0x71245+2*(stage-1)+(j&1)-early);
            }
            if(area>1){
                constexpr unsigned pairs[]={0x2c9468,0x2c9558,0x2c9660};
                constexpr unsigned keys[]={0x2cf918,0x2d0940,0x2d1a5c};
                constexpr unsigned groups[]={0x2ce398,0x2ce744,0x2ceaf4};
                jump(areas[3*(stage-1)].entry-44,entry-44);
                for(unsigned j=0;j<4;++j)patch(pairs[stage-1]+4*j-bias,next+(j&1));
                unsigned key=keys[stage-1]-cameras;
                for(unsigned j=0;j<2;++j){
                    patch(key+0x44*j,next+j);
                    patch(key+0x74+4*j,next+j);
                }
                patch(key+0x88,part);
                patch(groups[stage-1]-bias,group);
            }
        }
        s.changing=c;
    };
    if(!s.initialized){
        if(frame<90 || read(0x2ce320-bias)!=0x40003 || read(0x2ce324-bias)!=0xcf-early ||
           read(0x2cfad4-cameras)!=0x711bf-early || read(0x2cf1f0-bias)!=0xfffc08ab ||
           read(0x2d20c4-cameras)!=0x711a0-early)return 0;
        s.initialized=true;
        if(int c=selection()){
            prepare(c,true);
            std::fprintf(stderr,"[chapter] start %d at %u\n",c,frame);
        }
    }
    const unsigned t=0x16c87a0-delta;
    const unsigned pc=read(t+16)+bias, ret=read(t+52)+bias;
    const unsigned local=0x187d140-delta, flags=read(0x1df5674-delta);
    const unsigned at=read(local+0x820);
    const unsigned raw=at>=0x100000 && at<=0x1fffffc ? read(at):0;
    const unsigned scene=raw+early;
    if(peer && request){
        s.pending=request;
        return 0;
    }
    if(s.pending){
        request=s.pending;
        s.pending=0;
    }
    // The four shared event slots remember already spawned encounters even
    // after their tasks retire. Only drop idle entries while both cameras
    // are on the loading bridge. Otherwise restarting skips the first wave.
    if(s.changing && scene==areas[s.changing-1].next+side){
        for(unsigned slot=0x187f420-delta;slot<0x187f440-delta;slot+=8){
            const auto code=read(slot);
            if(code>=0x187f780-delta && code<0x18fc780-delta && !read(slot+4))put(slot,0);
        }
    }
    if(qa){
        static unsigned prev=0;
        if((scene!=prev || frame%150==0 || request) && frame>=800){
            prev=scene;
            std::fprintf(stderr,"[chapter QA] %u scene=%x vm=%x %x %x %x task=%x flags=%x/%x state=%x\n",
                frame,scene,pc,ret,read(t+56)+bias,read(t+92),read(t+12)+bias,read(local+0x830),read(local+0x14d0),flags);
        }
    }
    if(read(t+12)!=0x2cdd70-bias || read(t+36)!=t+40 || read(t+40)!=read(t+16) ||
       read(t+48)!=0x2cdde8-bias)return 0;
    // Three areas have two consecutive gameplay waits, one per section.
    const bool first=pc==0x2cf390 && read(t+60)==0x2cf00c-bias;
    const bool regular=pc==0x2cf1f0 && read(t+56)==0x2cf274-bias;
    if(side && s.changing && (first || regular) && ret==areas[s.changing-1].entry+60 &&
       scene==areas[s.changing-1].next+1 && (read(local+0x830)&0x600000)==0x600000){
        const unsigned track=areas[s.changing-1].scene+1-early;
        put(local+0xc84,(read(local+0xc84)&0xffff)|(track<<16));
        put(local+0x830,(read(local+0x830)&~0x80660003u)|0x48000);
        std::fprintf(stderr,"[chapter] release P2 bridge at %u\n",frame);
    }
    if(!(flags&0x100) || (flags&0xc000) || (!regular && !first))return 0;
    int current=0;
    for(int i=0;i<9;++i){
        const bool split=i==1 || i==5 || i==6;
        if(ret==areas[i].entry+60 && split==first)current=i+1;
    }
    if(regular){
        if(ret==0x2ce588)current=2;
        if(ret==0x2cea1c)current=6;
        if(ret==0x2cec04)current=7;
    }
    if(!current)return 0;
    // After 711b0 the two closing cameras wrap to 7119c and 7119e.
    // They still belong to Final Battle on both boards.
    if(current==9 && ((scene>=0x711aa && scene<=0x711b1) ||
                       (scene>=0x7119c && scene<=0x7119f)))current=10;
    if(s.changing){
        if(current!=s.changing)return 0;
        restore();
        s.changing=0;
        std::fprintf(stderr,"[chapter] loaded %d scene=%x frame=%u\n",current,scene,frame);
    }
    if(request<1 || request>10)return current;
    std::fprintf(stderr,"[chapter] %d -> %d at %u\n",current,request,frame);
    prepare(request,false);
    const auto [entry,next,part,initial]=areas[request-1];
    const unsigned stage=std::min(3,1+(request-1)/3), area=1+(std::min(request,9)-1)%3;
    const unsigned group=0x80fe0+std::min(request,9)-1+(stage==3)-early;
    // Run cleanup without awarding an area-clear score. The temporary
    // commands end immediately before the destination's normal load barrier.
    const unsigned script[]={
        0x40003,0xcf-early,stage,area,0,0x40003,0xcc-early,stage,area,1,
        0x20003,0xa3,read(entry+48-bias)-1,0xf38,0x5202d-early,0x26,0x77,0x26,0x80,
        0x58,group,0x56+((stage-1)<<16),0xf38,0x52027-early
    };
    const unsigned start=entry-44-bias-sizeof(script);
    unsigned atScript=start;
    for(unsigned v:script){patch(atScript,v);atScript+=4;}
    // Retire both old camera tracks through the standard 1-2 bridge.
    for(unsigned i=0;i<2;++i){
        patch(0x2cfaec+0x44*i-cameras,next+i-early);
        patch(0x2cfbb8+4*i-cameras,next+i-early);
        unsigned p=local+0xca0*i;
        const unsigned track=(i^side?0x11c5:0x11bf)-early;
        put(p+0xc84,(read(p+0xc84)&0xffff)|(track<<16));
        put(p+0x830,(read(p+0x830)&~0x60003u)|0x48000);
    }
    patch(0x2cfbac-cameras,part);
    if(first){
        // Unwind the nested section wait to the ordinary area completion wait.
        put(t+16,0x2cf1f0-bias);put(t+40,0x2cf1f0-bias);put(t+44,0x2cf1e4-bias);
        put(t+56,0x2cf274-bias);put(t+60,0x10);put(t+64,0);
        put(t+92,(read(t+92)&0xff00ffff)|0x30000);
    }
    put(t+52,start);
    return 0;
}
