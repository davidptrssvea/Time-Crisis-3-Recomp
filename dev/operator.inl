namespace tc3op {
    // Decimal digits in TC3_ARCADE: Free Play, starting life, difficulty.
    int selection(){
        static const int value=[]{
            const char* p=std::getenv("TC3_ARCADE");
            if(!p || std::strlen(p)!=3 || p[0]<'0' || p[0]>'1' ||
               p[1]<'1' || p[1]>'9' || p[2]<'0' || p[2]>'4')return -1;
            return 100*(p[0]-'0')+10*(p[1]-'0')+(p[2]-'0');
        }();
        return value;
    }
    unsigned half(const unsigned char* ram,unsigned addr){
        uint16_t x;
        std::memcpy(&x,ram+addr,sizeof(x));
        return x;
    }
    unsigned life(const unsigned char* ram,unsigned delta){
        return half(ram,0x1926450-delta);
    }
    // Both initial backup checks and a later factory restore run at boot.
    // Wait for the card to populate its validated options, before player creation.
    // Do not write to backup media or overwrite further changes in TEST.
    void apply(unsigned char* ram,unsigned delta,uint64_t frame,bool qa){
        static bool ready=false;
        const int chosen=selection();
        if(ready)return;
        const auto lang=std::getenv("TC3_LANGUAGE");
        const bool localized=delta!=0x2b00 && lang && lang[0]>='1' && lang[0]<='4' && !lang[1];
        if(chosen<0 && !localized)return;
        auto get=[&](unsigned addr){return half(ram,addr-delta);};
        if(get(0x192644a)<1 || get(0x192644a)>9 || get(0x192644c)<1 || get(0x192644c)>9 ||
           get(0x192644e)>1 || life(ram,delta)<1 || life(ram,delta)>9 || get(0x1926452)>4)return;
        if(localized){
            uint16_t id=lang[0]-'0';
            std::memcpy(ram+0x1926534-delta,&id,sizeof(id));
        }
        ready=true;
        if(chosen<0)return;
        const uint16_t options[]={uint16_t(chosen/100),uint16_t(chosen/10%10),uint16_t(chosen%10)};
        if(qa)std::fprintf(stderr,"[TC3 arcade] tick=%llu default=%u%u%u selected=%03d\n",
            (unsigned long long)frame,get(0x192644e),life(ram,delta),get(0x1926452),chosen);
        std::memcpy(ram+0x192644e-delta,options,sizeof(options));
    }
    void report(const unsigned char* ram,unsigned delta,uint64_t frame){
        if(!std::getenv("TC3_QA_RULES") && !std::getenv("TC3_QA_MENU"))return;
        auto get=[&](unsigned addr){return half(ram,addr-delta);};
        auto word=[&](unsigned addr){unsigned v;std::memcpy(&v,ram+addr-delta,4);return v;};
        static unsigned prev=~0u;
        const auto now=100*get(0x192644e)+10*life(ram,delta)+get(0x1926452);
        if(now!=prev || frame%120==0 || (std::getenv("TC3_QA_MENU") && frame%20==0))
            std::fprintf(stderr,"[TC3 rules] tick=%llu card=%03u life=%u difficulty=%u hp=%u credits=%u menu=%u/%u/%u\n",
                (unsigned long long)frame,now,word(0x187ce38),word(0x187ebe0),word(0x187cec0),
                get(0x19266ba),get(0x192639e),get(0x192639c),get(0x19263a0));
        if(frame%20==0)
            std::fprintf(stderr,"[TC3 board] tick=%llu battery=%u blink=%u cabinet=%u language=%u\n",
                (unsigned long long)frame,get(0x19263dc),get(0x19263d8),get(0x1926536),get(0x1926534));
        prev=now;
    }
}
