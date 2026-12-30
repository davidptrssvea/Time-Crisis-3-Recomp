#include <array>
#include <cstring>
#include <cstdlib>
#include <cstdio>
#include <cstdint>
namespace tc3 {
    // Session-local AC RAM for the standalone TEST cabinet. The board performs
    // its usual validation, bank switching, recovery and diagnostics.
    struct ServiceBackup {
        using Bank=std::array<unsigned char,400>;
        Bank banks[2]{};
        ServiceBackup(unsigned card,const unsigned char* calibration) {
            Bank& first=banks[0];
            std::memcpy(first.data(),"TST-00A ",8);
            first[5]=static_cast<unsigned char>('0'+card);
            // Factory values with cabinet type SINGLE.
            const uint16_t setup[]={2,1,0,4,uint16_t(card==1?2:3),0,7,7,5,5,
                                    uint16_t(card!=1),1,uint16_t(card==3),0};
            std::memcpy(first.data()+8,setup,sizeof(setup));
            for(unsigned i=0;i<4;i++)std::memcpy(first.data()+36+i*16,calibration,16);
            unsigned sum=0;
            for(unsigned i=0;i<396;i++)sum+=first[i];
            std::memcpy(first.data()+396,&sum,4);
            banks[1]=first;
            if(std::getenv("VPN3_HIDDEN_PROBE")){
                const auto fault=std::getenv("TC3_QA_BAD_BANK");
                if(fault && (*fault=='1'||*fault=='2'))banks[0][396]^=1;
                if(fault && *fault=='2')banks[1][396]^=1;
            }
        }
    };
    bool serviceTransfer(unsigned card,unsigned delta,unsigned pc,unsigned char* ram,unsigned cmd,unsigned gp){
        const bool read=pc==0x1a4874;
        if(!read && pc!=0x1a4a98 && pc!=0x1a5ad4)return false;
        const auto test=std::getenv("TC4_OPERATOR_TEST");
        if(!test || std::strcmp(test,"1") || std::getenv("TC4_LINK_ID") ||
           cmd>0x2000000-16 || gp<0x7664 || gp-0x7664>0x2000000-4)return false;
        unsigned args[4];
        std::memcpy(args,ram+cmd,sizeof(args));
        const unsigned addr=args[read?1:2],buf=args[read?2:1];
        // Normal writes use an EE stack buffer in the upper 32 MiB.
        if((addr!=0x50000004 && addr!=0x50000194) || args[3]!=400 || buf<0x100000 || buf>0x4000000-400)return false;
        static ServiceBackup device(card,ram+0x1925540-delta);
        const unsigned index=addr==0x50000004?0:1;
        auto& bank=device.banks[index];
        if(read)std::memcpy(ram+buf,bank.data(),bank.size());
        else std::memcpy(bank.data(),ram+buf,bank.size());
        unsigned done=1;
        std::memcpy(ram+gp-0x7664,&done,4);
        if(std::getenv("TC3_QA_MENU"))std::fprintf(stderr,"[TC3 backup] %s bank=%u\n",read?"read":"write",index);
        return true;
    }
}
