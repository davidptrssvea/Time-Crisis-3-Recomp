from translate import *
def device():
 s=(repo/'system256/arcade_ata_probe.h').read_text()
 s=s[:s.index('    void identify()')]+(dev/'dvd.inl').read_text()+'\n'+s[s.index('public:'):]
 s=s.replace('TC4_TEST_HDD','TC3_DVD').replace('== 512;', '== 2048;').replace('/ 512;', '/ 2048;').replace('sectorBytes = 512u','sectorBytes = 2048u')
 s=s.replace('constexpr size_t cacheCapacity','signature();\n        constexpr size_t cacheCapacity').replace('TC4 CHD','TC3 DVD')
 s=s.replace('return pendingDma == (write ? Dma::Write : Dma::Read);','return !write && pendingDma==Dma::Read;')
 s=s[:s.index('        if (write)\n        {')]+'        complete();\n        return true;\n    }\n'+s[s.index('    uint16_t read(uint32_t address)'):]
 s=s.replace('if (cursor == transfer.size())\n            status = 0x50;', 'if (cursor == transfer.size()) complete();')
 s=s.replace('registers[4] = 0;\n                registers[5] = 0;', 'signature(); collecting=false;')
 s=s.replace('if (reg == 0)\n            return false;', '''if (reg == 0){
            if(modeBytes){
                modeBytes-=std::min(modeBytes,2u);
                if(!modeBytes){complete();return interruptPending;}
                return false;
            }
            if(collecting && packetBytes<12){
                packet[packetBytes++]=uint8_t(value);
                packet[packetBytes++]=uint8_t(value>>8);
                if(packetBytes==12){executePacket();return interruptPending;}
            }
            return false;
        }''')
 s=s[:s.index('        case 0x00: busyReads')]+'''        case 0x00: busyReads=1;return false;
        case 0x08: signature();return false;
        case 0xa0:
            modeBytes=0;collecting=true;packetBytes=0;status=0x58;registers[2]=1;interruptPending=false;return false;
        case 0xa1:
            transfer.resize(512);transfer[0]=0x80;transfer[1]=0x85;transfer[98]=0;transfer[99]=3;
            transfer[126]=7;transfer[127]=4;status=0x58;break;
        case 0xec:fail();signature();error=4;break;
        case 0xe5: registers[2]=0xff;break;
        case 0xef: break;
'''+s[s.index('        default: fail(); break;'):]
 s=s.replace('        const bool valid = std::fread',r'''        if(std::strlen(path)>4 && !_stricmp(path+std::strlen(path)-4, ".iso")){
            if(_fseeki64(file,0,SEEK_END)){std::fclose(file);return;}
            const int64_t size=_ftelli64(file);
            if(size<=0 || size%2048 || size/2048>UINT32_MAX){std::fclose(file);return;}
            sectors=uint64_t(size)/2048;
            iso=file;
            disk=file;
            signature();
            std::fprintf(stderr,"[TC3 DVD] attached read-only ISO, %llu sectors\n",(unsigned long long)sectors);
            return;
        }
        const bool valid = std::fread''')
 s=s.replace('        if (disk && closeDisk)', '        if (iso) std::fclose(iso);\n        if (disk && closeDisk)')
 return s

