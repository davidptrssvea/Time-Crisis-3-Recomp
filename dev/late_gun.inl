// The local JVS sample is in the first cabinet's bank on both linked PCs.
// Patch the two live switches before TC3 derives press/release edges, and
// supply the very same point before the original gun calibration function.
extern "C" void tc3LateGun(unsigned char* ram,unsigned delta,unsigned tick,bool point){
    if(!tc4LowLatency() || !ram)return;
    static thread_local unsigned previous=~0u;
    static thread_local uint64_t shot=0;
    if(!tc4Playing.load()){previous=~0u;shot=0;return;}
    auto word=[&](unsigned addr){unsigned v;std::memcpy(&v,ram+addr,4);return v;};
    const unsigned p=0x1921d70-delta;
    if(word(0x19266a8-delta)!=p || word(0x19266b0-delta)!=0 ||
       (word(0x1df5674-delta)&0xc100)!=0x100 || word(0x187ce9c-delta)!=0x187d010-delta)return;
    if(previous!=tick){shot=tc4LatestGun.load();previous=tick;}
    if(!(shot>>63))return;
    const unsigned b=unsigned(shot>>32);
    const unsigned sw=((b&1)<<8)|((b&4096)>>8);
    const unsigned x=(shot>>16)&65535,y=shot&65535;
    if(x>1023 || y>255)return;
    auto read=[&](unsigned offset){uint16_t v;std::memcpy(&v,ram+p+offset,2);return unsigned(v);};
    auto put=[&](unsigned offset,uint16_t v){std::memcpy(ram+p+offset,&v,2);};
    const unsigned old=read(0x12),ox=read(0x96),oy=read(0x9a);
    put(0x12,(old&~0x110u)|sw);
    put(0x96,x);
    put(0x9a,(oy&0x8000u)|y);
    static const bool trace=std::getenv("VPN3_HIDDEN_PROBE") && std::getenv("TC3_QA_LATE");
    if(trace){
        static thread_local unsigned n[2]{},different[2]{};
        ++n[point];
        different[point]+=((old&0x110u)!=sw || x!=ox || y!=(oy&32767));
        if(n[point]<=12 || n[point]%600==0)
            std::fprintf(stderr,"[late] f=%u phase=%d n=%u changed=%u old=%x,%u,%u now=%x,%u,%u\n",
                tick,int(point),n[point],different[point],old,ox,oy,read(0x12),read(0x96),read(0x9a));
    }
}