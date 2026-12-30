            // Single local IEEE 1394 node. No remote links or sockets.
            if (iequals(call.library, "ilink") && (call.ordinal==4 || call.ordinal==27 || call.ordinal==28)) {
                if(call.ordinal==27 && a0){memory.write32(a0,0x00000001); memory.write32(a0+4,0x00000001);}
                setV0(call.ordinal==28?0xffc0:0);
                return ImportDisposition::Handled;
            }
            if (iequals(call.library, "ilsocket")) {
                static unsigned n=0;
                if(n++<40)std::fprintf(stderr,"[TC3 solo] socket %u %x %x %x\n",call.ordinal,a0,cpu.gpr[5],cpu.gpr[6]);
                static unsigned nextFd=1; setV0(call.ordinal==8?nextFd++:call.ordinal==13 || call.ordinal==15?-1:0);
                return ImportDisposition::Handled;
            }

