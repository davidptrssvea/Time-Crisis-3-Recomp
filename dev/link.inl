// TC3 packs three i.Link datagrams per game update. Keep the guest
// packer, check bytes, command decoder and link state machine intact.
// TC4's existing input and pause DLL owns the prefix of this mapping.
#include <atomic>
namespace tc3 {
// An EE thread waiting for the other board cannot reach its normal pause checkpoint.
static std::atomic<bool> pauseRequest{false},parked{false};
constexpr unsigned start=279040, stride=2048, bytes=3*492;
struct Slot {
    volatile LONG sequence, valid, stop, reserved;
    unsigned char data[bytes];
};
static_assert(sizeof(Slot)<stride);
struct Pair {
    unsigned char *map=nullptr;
    unsigned seat=0, seq=0, sent=0, received=0;
    HANDLE handle=nullptr, ready[2]{};
    void stop(){
        if(map){
            InterlockedExchange(&slot(seat,0).stop,1);
            SetEvent(ready[seat]);
        }
    }
    bool trace=false;
    Slot &slot(unsigned s,unsigned n){return *reinterpret_cast<Slot*>(map+start+stride*(2*s+(n&1)));}
    Pair(){
        const auto id=std::getenv("TC4_LINK_ID"), side=std::getenv("TC4_LINK_SIDE");
        if(!id || !side || !std::getenv("TC3_LINK"))return;
        if(std::strlen(id)!=42 || std::strncmp(id,"Local\\TC4-",10) || std::strspn(id+10,"0123456789abcdef")!=32)std::exit(60);
        handle=OpenFileMappingA(FILE_MAP_WRITE,FALSE,id);
        if(!handle)std::exit(61);
        map=(unsigned char*)MapViewOfFile(handle,FILE_MAP_WRITE,0,0,start+4*stride);
        if(!map)std::exit(62);
        seat=side[0]=='2';
        for(unsigned n=0;n<2;++n){
            auto label=std::string(id)+(n?"-tc3b":"-tc3a");
            ready[n]=CreateEventA(nullptr,FALSE,FALSE,label.c_str());
            if(!ready[n])std::exit(62);
        }
        trace=std::getenv("VPN3_HIDDEN_PROBE")!=nullptr;
        std::fprintf(stderr,"[pair] open P%u\n",seat+1);
    }
    ~Pair(){
        if(map){stop();UnmapViewOfFile(map);}
        for(auto event:ready)if(event)CloseHandle(event);
        if(handle)CloseHandle(handle);
    }
    unsigned exchange(PS2Runtime *runtime,unsigned char* ram,unsigned dest,unsigned delta,unsigned gp,unsigned tick){
        auto word=[&](unsigned at){unsigned v;std::memcpy(&v,ram+at,4);return v;};
        if(dest>0x2000000-bytes || dest<0x100000)std::exit(63);
        auto &tx=slot(seat,++seq);
        auto &rx=slot(!seat,seq);
        auto &status=slot(!seat,0);
        tx.valid=word(gp-0x7280)!=0;
        if(tx.valid){std::memcpy(tx.data,ram+0x1df48c0-delta,bytes);++sent;}
        InterlockedExchange(&tx.sequence,LONG(seq));
        SetEvent(ready[seat]);
        auto deadline=GetTickCount64()+30000;
        while(pauseRequest.load() || unsigned(InterlockedCompareExchange(&rx.sequence,0,0))!=seq){
            const bool stopHere=pauseRequest.load();
            parked.store(stopHere);
            if(stopHere)deadline=GetTickCount64()+30000;
            if(status.stop || runtime->isStopRequested() || GetTickCount64()>deadline){
                const bool timedOut=!status.stop && !runtime->isStopRequested();
                std::fprintf(stderr,"[pair] peer ended f=%u seq=%u stop=%ld timeout=%u\n",tick,seq,status.stop,unsigned(timedOut));
                runtime->requestStop();
                return 0;
            }
            WaitForSingleObject(ready[!seat],stopHere?5:50);
            // Pausing either game can suspend the guest indefinitely.
            auto state=reinterpret_cast<volatile LONG*>(map);
            if(state[2]>=2 || state[139280/4+2]>=2)deadline=GetTickCount64()+30000;
        }
        parked.store(false);
        if(rx.valid){std::memcpy(ram+dest,rx.data,bytes);++received;}
        if(trace && (seq<3 || seq%120==0 || seq==45)){
            unsigned state=0x1de9200-delta;
            std::fprintf(stderr,"[pair] P%u f=%u seq=%u tx=%u rx=%u detected=%u node=%u state=%u flags=%x side=%x mode=%x len=%u/%u msg=%02x%02x%02x%02x\n",
                seat+1,tick,seq,sent,received,word(gp-0x72ac),word(gp-0x7244+(delta==0x2b00?4:0)),word(state),word(state+4),word(0x1df567c-delta),word(0x1df5674-delta),word(gp-0x7280),word(gp-0x7284),tx.data[3],tx.data[4],tx.data[7],tx.data[8]);
        }
        return rx.valid?1:0;
    }
};
static Pair pair;
}

extern "C" void tc3Disconnect(){tc3::pair.stop();}
extern "C" bool tc3PeerEnded(){
    auto &pair=tc3::pair;
    return pair.map && pair.slot(!pair.seat,0).stop!=0;
}

extern "C" bool tc3LinkParked(){return tc3::parked.load();}
extern "C" void tc3PauseLink(bool on){tc3::pauseRequest.store(on);}
