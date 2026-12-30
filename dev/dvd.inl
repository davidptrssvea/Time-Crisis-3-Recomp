// Read-only ATAPI device. TC3 uses 2048-byte DVD sectors and 12-byte packets.
    std::FILE* iso=nullptr;
    std::array<uint8_t,12> packet{};
    size_t packetBytes=0;
    bool collecting=false;
    unsigned modeBytes=0;
    void signature(){
        registers[2]=registers[3]=1;
        registers[4]=0x14;
        registers[5]=0xeb;
        error=1;
    }
    void complete(){
        registers[2]=3;
        status=0x50;
        pendingDma=Dma::None;
        interruptPending=(control&2)==0;
    }
    void sendData(bool dma){
        if(transfer.empty()){ complete(); return; }
        registers[2]=2;
        registers[4]=uint8_t(transfer.size());
        registers[5]=uint8_t(transfer.size()>>8);
        status=0x58;
        if(dma){pendingDma=Dma::Read;interruptPending=false;}
        else interruptPending=(control&2)==0;
    }
    void executePacket(){
        collecting=false;
        const auto *p=packet.data();
        bool dma=registers[1]&1;
        if(trace){
            std::fprintf(stderr,"[DVD] packet");
            for(auto b:packet)std::fprintf(stderr," %02x",b);
            std::fprintf(stderr," dma=%d control=%02x\n",dma,control);
        }
        refresh();
        auto put32=[&](size_t o,uint32_t v){
            for(int i=0;i<4;i++)transfer[o+i]=uint8_t(v>>(24-i*8));
        };
        switch(p[0]){
        case 0x00: case 0x1b: case 0x1e: case 0x2b: case 0xbb: break;
        case 0x03:
            transfer.resize(18);transfer[0]=0x70;transfer[7]=10;break;
        case 0x12:
            transfer.resize(36);transfer[0]=5;transfer[1]=0x80;transfer[3]=2;transfer[4]=31;
            memcpy(transfer.data()+8,"TC3     DVD-ROM         1.00",28);break;
        case 0x25:
            transfer.resize(8);put32(0,uint32_t(sectors-1));put32(4,2048);break;
        case 0x28: case 0xa8: {
            unsigned lba=unsigned(bigEndian(p+2,4)), count=unsigned(p[0]==0x28?bigEndian(p+7,2):bigEndian(p+6,4));
            if(count>4096 || lba+uint64_t(count)>sectors){fail();return;}
            transfer.resize(size_t(count)*2048);
            ++readRequests;
            if(iso){
                if(_fseeki64(iso,int64_t(lba)*2048,SEEK_SET)!=0 ||
                   std::fread(transfer.data(),2048,count,iso)!=count){fail();return;}
                break;
            }
            for(unsigned i=0;i<count;++i){
                const auto perHunk=hunkBytes/sectorBytes;
                const auto block=(lba+i)/perHunk;
                auto index=block%cachedHunks.size();
                auto *buf=hunkCache.data()+index*hunkBytes;
                if(cachedHunks[index]!=block){
                    cachedHunks[index]=UINT32_MAX;
                    if(readHunk(disk,uint32_t(block),buf)){fail();return;}
                    cachedHunks[index]=uint32_t(block);++cacheMisses;
                }else ++cacheHits;
                memcpy(transfer.data()+size_t(i)*2048,buf+((lba+i)%perHunk)*sectorBytes,2048);
            }
            break;
        }
        case 0x43:
            transfer.resize(20);transfer[1]=18;transfer[2]=1;transfer[3]=1;
            transfer[5]=0x14;transfer[6]=1;transfer[13]=0x14;transfer[14]=0xaa;
            put32(16,uint32_t(sectors));break;
        case 0x46:transfer.resize(8);transfer[3]=4;transfer[7]=0x10;break;
        case 0x55:
            modeBytes=unsigned(bigEndian(p+7,2));
            if(modeBytes){
                registers[2]=0;registers[4]=p[8];registers[5]=p[7];
                status=0x58;interruptPending=(control&2)==0;return;
            }
            break;
        case 0x5a:transfer.resize(8);transfer[1]=6;transfer[2]=0x41;break;
        case 0xad:
            transfer.resize(2052);transfer[0]=8;transfer[1]=2;transfer[4]=1;
            transfer[5]=0xf;transfer[6]=1;put32(8,0x30000);put32(12,uint32_t(0x30000+sectors-1));break;
        default:std::fprintf(stderr,"[DVD] unsupported packet %02x\n",p[0]);fail();interruptPending=true;return;
        }
        if(p[0]==0x12 || p[0]==3)transfer.resize(std::min<size_t>(transfer.size(),p[4]));
        if(p[0]==0x43 || p[0]==0x46 || p[0]==0x5a || p[0]==0xad)
            transfer.resize(std::min<size_t>(transfer.size(),bigEndian(p+(p[0]==0xad?8:7),2)));
        if(transfer.size()%2)transfer.push_back(0);
        sendData(dma);
    }

