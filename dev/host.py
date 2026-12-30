from translate import *
import subprocess,shutil
os.chdir(repo)
host=(repo/'system256/host-fileio-ata-overlay.cpp').read_text()
host=host.replace("static const Vpn3GuestApi guestApi", "extern \"C\" { unsigned tc3Gp=0; void tc3FilmPacket(unsigned,bool); void tc3Weapon(unsigned char*,unsigned,unsigned); void tc3LateGun(unsigned char*,unsigned,unsigned,bool); }\nstatic int tc3Set=2;\nstatic const Vpn3GuestApi guestApi")
host=host[:host.index('        if (target == 0x10e6a0u')]+r'''
        if (source==0x100318) tc3Gp=getRegU32(ctx,28);
        // A blocking receive on a cabinet without a peer must yield the EE.
        const unsigned delta=tc3Set==1?0x2b00:tc3Set==3?0xc00:0;
        const unsigned io=tc3Set==1?0x2650:tc3Set==3?0xa30:0;
        const unsigned lib=tc3Set==1?0x2c0:tc3Set==3?0xa0:0;
        const unsigned gunSite=source-(tc3Set==1?0x90u:0u);
        if((gunSite==0x125870u && target==(tc3Set==1?0x1a3520u:tc3Set==3?0x1a36b0u:0x1a3750u)) ||
           (gunSite==0x125e84u && target==(tc3Set==1?0x19a1d0u:tc3Set==3?0x19a270u:0x19a310u)))
            tc3LateGun(ram,delta,unsigned(runtime->memory().gs().vsyncTick.load()),gunSite==0x125e84u);
        if(source==(tc3Set==1?0x15dedcu:tc3Set==3?0x15dfccu:0x15e06cu) &&
           target==(tc3Set==1?0x15ec00u:tc3Set==3?0x15ecf0u:0x15ed90u))
            tc3Weapon(ram,getRegU32(ctx,4),delta);
        if(target==(tc3Set==1?0x191bb8u:tc3Set==3?0x191c58u:0x191cf8u) &&
           tc3::serviceTransfer(tc3Set,delta,source+(tc3Set==1?0x230u:tc3Set==3?0xa0u:0u),
                                ram,getRegU32(ctx,5),getRegU32(ctx,28))){
            setReturnU32(ctx,0);ctx->pc=next;
            return false;
        }
        if ((source+io==0x253328u && target+lib==0x208080u) || (source+io==0x253290u && target+lib==0x207f50u)){
            ctx->pc=next;
            std::fprintf(stderr,"[TC3 solo] waiting for peer on %x\n",source);
            runtime->eeScheduler().sleepCurrent();
            return false;
        }
        // ACRAM banks uploaded by the cabinet loader. Supply the selected card's
        // data to the synchronous scene table read, independently of other I/O.
        if(source==(tc3Set==1?0x26bb20:tc3Set==3?0x26d7d0:0x26e200) && target==(tc3Set==1?0x1a4290:tc3Set==3?0x1a4420:0x1a44c0)){
            auto word=[&](unsigned a){uint32_t x;std::memcpy(&x,ram+a,4);return x;};
            unsigned off=word(0x1926738-delta),count=word(0x1926734-delta),dest=word(0x192673c-delta);
            if(dest+delta==0x187f780 && count==0x7d000 && off%count==0 && off/count<3){
                std::string file="mc0/TC3DATA"+std::to_string(off/count);
                auto f=std::fopen(file.c_str(),"rb");
                bool ok=f && std::fread(ram+dest,1,count,f)==count;
                if(f)std::fclose(f);
                if(ok){
                    unsigned done=1; std::memcpy(ram+getRegU32(ctx,28)-0x766c,&done,4);
                    setReturnU32(ctx,1);ctx->pc=next;
                    std::fprintf(stderr,"[TC3 ACRAM] %s loaded\n",file.c_str());
                    return false;
                }
            }
        }
        // The second half of the Continue dial is a REF of 64 quadwords
        // from the same CLUT with a four-byte offset. Apply the DMA
        // quadword alignment only to the two known dial upload sites.
        if (target==(tc3Set==1?0x205250u:tc3Set==3?0x205470u:0x205510u)) {
            const unsigned site=source+(tc3Set==1?0x2430u:tc3Set==3?0xa30u:0u);
            const unsigned cbp=getRegU32(ctx,9);
            if ((site==0x2395ecu || site==0x239694u) && (cbp==0x3ff4u || cbp==0x3ffcu) &&
                getRegU32(ctx,7)==64u && (getRegU32(ctx,8)&15u)==4u)
                ctx->r[8]=_mm_and_si128(ctx->r[8],_mm_set_epi32(-1,-1,-1,-16));
        }
        // Original film buffer selector in the three supplied EE executables.
        if(target==(tc3Set==1?0x14e3a0u:tc3Set==3?0x14e440u:0x14e4e0u)){
            auto word=[&](uint32_t a){uint32_t x=0;if(a<=0x1fffffc)std::memcpy(&x,ram+a,4);return x;};
            const unsigned root=word(getRegU32(ctx,28)-0x7918u);
            const unsigned caller=source+(tc3Set==1?16u:tc3Set==3?160u:0u);
            if(root && root<0x1ffffd0u)tc3FilmPacket(word(root+0x28u), caller==0x14a278u || caller==0x14a30cu);
        }
        static const char *watch = std::getenv("TC3_WATCH");
        if(watch && tc3Set==2 && std::getenv("VPN3_HIDDEN_PROBE")){
            const auto v=runtime->memory().gs().vsyncTick.load();
            if((target==0x169530 && source==0x16420c) || target==0x163500){
                auto word=[&](unsigned a){uint32_t x=0;if(a<0x1fffffc)std::memcpy(&x,ram+a,4);return x;};
                auto id=getRegU32(ctx,4)&65535u;
                unsigned scene=word(0x187d960);
                std::fprintf(stderr,"[scene] tick=%llu source=%x a0=%x a1=%x index=%x ptr=%x state=%x flags=%x current=%x:",(unsigned long long)v,source,getRegU32(ctx,4),getRegU32(ctx,5),word(0x19269b0+id)&255,word(0x1928ba0+4*id),word(0x1df5674),word(0x187d970),scene);
                for(unsigned i=0;i<16;++i)std::fprintf(stderr," %x",word(scene+4*i));
                std::fprintf(stderr,"\n");
            }
        }
        return runtime->dispatchGuestBranch(ram,ctx,target,source,next,static_cast<PS2Runtime::GuestBranchKind>(kind),label);
''' +host[host.index('    },\n    [](PS2Runtime *runtime, uint32_t cycles)'):]
host=host.replace('vpn3-guest.dll','tc3-guest.dll')
host=host.replace('    return vpn3RuntimeMain(argc, argv);',r'''    if(argc==1){
        char file[]="TC3.elf";
        char *params[]={argv[0],file,nullptr};
        return vpn3RuntimeMain(2,params);
    }
    return vpn3RuntimeMain(argc, argv);''')
host='extern "C" void tc3ProfileInit(const wchar_t*,unsigned);\n'+host
host=host.replace('    const auto modulePath =',(dev/'launch.inl').read_text()+'    const auto modulePath =')
host=host.replace('#include <windows.h>', '#include <windows.h>\n'+(dev/'link.inl').read_text()+'\n'+(dev/'backup.inl').read_text() + r"""
extern "C" bool tc3SoloRight(){
    static const bool enabled=[]{
        const char* side=std::getenv("TC3_SOLO_P2");
        return side && !std::strcmp(side,"1") && !std::getenv("TC4_LINK_ID") &&
            !std::getenv("TC4_LINK_SIDE") && !std::getenv("TC4_OPERATOR_TEST");
    }();
    return enabled;
}
""")
host=host.replace('        if ((source+io==0x253328u',r'''        // Only the cabinet selector changes. No second bus node or player input.
        const bool cabinetSwitch=target==(tc3Set==1?0x1a3490:tc3Set==3?0x1a3620:0x1a36c0);
        if(cabinetSwitch && tc3SoloRight()){
            setReturnU32(ctx,1);ctx->pc=next;
            return false;
        }
        if(tc3::pair.map) {
            unsigned pc=source+io;
            auto done=[&](unsigned v){setReturnU32(ctx,v);ctx->pc=next;return false;};
            if(pc==0x254168 || cabinetSwitch)
                return done(tc3::pair.seat);
            if(pc==0x2537c8)return done(tc3::pair.seat);
            if(pc==0x253a74 || pc==0x253a94)return done(492);
            if(pc==0x2537dc)
                return done(tc3::pair.exchange(runtime,ram,getRegU32(ctx,4),delta,getRegU32(ctx,28)-(tc3Set==1?4:0),
                    unsigned(runtime->memory().gs().vsyncTick.load())));
        }
        if ((source+io==0x253328u''')
rsp=Path('out/tc4load-system256-r14.exe.rsp').read_text().replace('out/tc4load-system256-r14.exe',str(root/os.environ.get('TC3_BUILD_EXE','TC3.exe'))).replace('out/host-icon.res','')
rsp+='\n/SUBSYSTEM:WINDOWS /ENTRY:mainCRTStartup\n'
from gun_transport import build as build_input
rsp=rsp.replace('out/tc4link.lib',build_input())
jobs=json.load(open('native/jobs.json'))
def compile_unit(name,body):
 g,p,flags=next((g,p,o) for g,p,o in jobs if Path(p).name==name and g in ('host','ps2_runtime','ps2_iop','kzgs'))
 src=work/name
 obj=src.with_suffix('.obj')
 if (name in ('ps2_runtime.cpp','ImGuiShim.cpp') and obj.exists() and (dev/'gun_display.h').stat().st_mtime>obj.stat().st_mtime) or not obj.exists() or not src.exists() or obj.stat().st_mtime<src.stat().st_mtime or src.read_text()!=body:
  src.write_text(body)
  sp.run(['cl','/I'+str(work),'/I'+str(repo),'/I'+str(Path(p).parent),*[('/FI'+str(repo/x[3:])) if x.startswith('/FI') else x for x in flags if x!='/GL'],'/Fo'+str(obj),str(src)],check=True)
 return str(obj)
from screen import graphics
host,rsp=graphics(host,rsp,compile_unit)
rsp=re.sub(r'out\\host-host-fileio-ata-overlay-\w+.obj',lambda m:compile_unit('host-fileio-ata-overlay.cpp',host),rsp)
emu=Path("native/ps2/ps2xIOP/src/emulator/iop_emulator.cpp").read_text()
emu=emu.replace('            if ((iequals(call.library, "atad")',(dev/'solo.inl').read_text()+'            if ((iequals(call.library, "atad")')
emu=emu.replace('const uint64_t deadline = totalCycles + kIopClockHz;', 'const uint64_t deadline = totalCycles + 4ull*kIopClockHz;')
emu=emu.replace('const uint32_t startResult = std::search','const uint32_t startResult = exportedLibraryName(module) == "accdvd" || std::search')
emu=emu.replace('return callFunction(address, a0, a1, a2, a3, gp);','if(tc3DiscCall && !kernel.inThread()){tc3DiscCall=false;return callStorageThread(address,a0,a1,a2,0x58u,gp);} return callFunction(address, a0, a1, a2, a3, gp);')
emu=emu.replace('RpcResult handleRpc(const RpcRequest &request)','bool tc3DiscCall=false; RpcResult handleRpc(const RpcRequest &request)').replace('return rpc.handleRpc(request, *this);','tc3DiscCall=request.sid==0x76500002u || request.sid==0x76550704u; auto result=rpc.handleRpc(request, *this);tc3DiscCall=false;return result;')
from audio import film_clock
emu=film_clock(emu)
rsp=rsp.replace("out/ps2_iop.lib",compile_unit("iop_emulator.cpp",emu)+"\nout/ps2_iop.lib")
sched=Path("system256/ps2xRuntime/src/lib/Kernel/EeScheduler.cpp").read_text()
sched=sched.replace('std::getenv("TC4_SUPER_SYSTEM256") && std::getenv("VPN3_HIDDEN_PROBE")','std::getenv("TC3_DVD") && std::getenv("VPN3_HIDDEN_PROBE")')
# The game waits on a RAM counter. There need not be an MMIO store after fromIPU finishes.
sched=sched.replace('    processDueDeadlines();\n    const uint32_t timerInterrupts', '    processDueDeadlines();\n    m_runtime.drainCompletedDmacHandlers(m_runtime.memory().getRDRAM());\n    const uint32_t timerInterrupts')
rsp=rsp.replace("out/ps2_runtime.lib",compile_unit("EeScheduler.cpp",sched)+"\nout/ps2_runtime.lib")
# TC3 gets its controls through the arcade JVS board. The guest also polls
# a development pad, including when a hidden run has no keyboard focus.
# Keep libpad's port/mode bookkeeping and explicit overrides, but leave the
# second, unbound input source at rest (both libpad and libpad2).
pad=Path("system256/ps2xRuntime/src/lib/Kernel/Stubs/Pad.cpp").read_text()
a=pad.index("            if (!useOverride)",pad.index("bool readPadPortData("))
b=pad.index("            fillPadStatus(outData, state, portState);",a)
assert "runtime->padBackend().readState(" in pad[a:b] and "applyKeyboardState(" in pad[a:b]
pad=pad[:a]+pad[b:]
rsp=rsp.replace("out/ps2_runtime.lib",compile_unit("Pad.cpp",pad)+"\nout/ps2_runtime.lib")
# Reuse TC4's pitch-preserving 48 kHz queue for the bursty arcade IOP.
audio=Path('system256/ps2xRuntime/src/lib/ps2_audio_stream.cpp').read_text().replace('TC4_SUPER_SYSTEM256','TC3_DVD').replace('[TC4 audio]','[TC3 audio]')
from audio import configure,spu2
mix=Path("native/ps2/ps2xIOP/src/emulator/core/iop_spu2.cpp").read_text()
rsp=rsp.replace("out/ps2_iop.lib",compile_unit("iop_spu2.cpp",spu2(mix))+"\nout/ps2_iop.lib")
audio=configure(audio)
rsp=rsp.replace("out/ps2_runtime.lib",compile_unit("ps2_audio_stream.cpp",audio)+"\nout/ps2_runtime.lib")
# Reapply after a card import copies the baseline shaders.
shader=Path('resources/shaders/dx11/interlace.fx')
basefx=(tc/shader).read_text()
first=basefx.index('// Weave shader')
last=basefx.index('// Bob shader',first)
newfx=basefx[:first]+(dev/'film_fields.hlsl').read_text()+'\n'+basefx[last:]
if (root/shader).read_text()!=newfx:
 (root/shader).write_text(newfx)
# TC3 can also exceed 4096 VIF1 tags. The last upload prepares the
# next frame's first meshes. Keep TC4's size and cycle guards intact.
memory=Path("system256/ps2xRuntime/src/lib/ps2_memory.cpp").read_text()
limit="allowLongChain = channelBase == kVif1Dma && isSuperSystem256();"
if memory.count(limit)!=1:raise RuntimeError("Cannot locate VIF1 chain guard")
memory=memory.replace(limit,"allowLongChain = channelBase == kVif1Dma;")
rsp=rsp.replace("out/ps2_runtime.lib",compile_unit("ps2_memory.cpp",memory)+"\nout/ps2_runtime.lib")
gs=Path("system256/ps2xRuntime/src/lib/gs/gs_kzgs_backend.cpp").read_text()
gs=gs.replace('std::getenv("VPN3_HIDDEN_PROBE") && std::getenv("TC4_SUPER_SYSTEM256")','std::getenv("VPN3_HIDDEN_PROBE") && std::getenv("TC3_DVD")')
gs=gs.replace('std::getenv("TC4_SUPER_SYSTEM256") && !std::getenv("TC4_TEST_UNBATCHED_GIF")','!std::getenv("TC4_TEST_UNBATCHED_GIF")')
gs=gs.replace("config.upscale = vpn3::rasterForSession(resolution);", """config.upscale = vpn3::rasterForSession(resolution);
        if(const auto id=std::getenv("VPN3_RESOLUTION");id && !std::getenv("TC4_LINK_ID")){
            if(std::string_view(id)=="uw1080")config.upscale=3;
            if(std::string_view(id)=="uw1440")config.upscale=4;
        }""")
gs=gs.replace("config = KzgsConfig{};","config = KzgsConfig{}; config.interlaceMode=1;")
# The board positions the 448-line display at NTSC line 54. The display
# rectangle starts at 50 in this backend. Translate both circuits equally.
gs=gs.replace('const uint64_t display[] = {', '''auto tc3Display=[](uint64_t reg){
            const auto height=(reg>>44)&0x7ffu;
            if(((reg>>12)&0x7ffu)==54 && ((reg>>32)&0xfffu)==2559 && (height==447 || height==895)){
                if(height==895) reg-=uint64_t(448)<<44;
                reg-=uint64_t(4)<<12;
            }
            return reg;
        };
        // The movie decoder draws full 448-line frames into a PSMCT24 surface.
        const bool movie=((display1>>44)&0x7ffu)==895 && ((dispfb1>>15)&63)==1;
        if(movie) smode2=1;
        // Reserve the weave shader slot for the full-frame TC3 film filter.
        const int mode=movie?2:1;
        if(config.interlaceMode!=mode) {
            config.interlaceMode=mode;
            kzgsUpdateConfig(config);
        }
        const uint64_t display[] = {''').replace('display1, registers.dispfb2, registers.display2, registers.extbuf','tc3Display(display1), registers.dispfb2, tc3Display(registers.display2), registers.extbuf')
hook="        if (scanoutTestFile)\n            data = inspectScanMask(data, size);"
if gs.count(hook)!=1:raise RuntimeError("Cannot locate GS packet hook")
gs=gs.replace(hook,(dev/"gif.inl").read_text()+"\n"+hook)
rsp=rsp.replace("out/ps2_runtime.lib",compile_unit("gs_kzgs_backend.cpp",gs)+"\nout/ps2_runtime.lib")
from pause import adapt
shim=Path('native/killzone/ext/kzgs/shim/ImGuiShim.cpp')
rsp=rsp.replace("out/kzgs.lib",compile_unit("ImGuiShim.cpp",adapt(shim.read_text()))+"\nout/kzgs.lib")
# TC4-compatible lamp and recoil protocol, with a separate loopback-only
# endpoint in hidden QA. Never announce a virtual cabinet to hardware in QA.
outputs=Path("system256/ps2xRuntime/src/lib/vpn3_cabinet_outputs.cpp").read_text()
outputs=outputs.replace("timecrs4","timecrs3").replace("TC4 OUTPUT","TC3 OUTPUT")
outputs=outputs.replace("constexpr int port = 8000;", 'const int port = std::getenv("VPN3_HIDDEN_PROBE") ? 38473 : 8000;')
outputs=outputs.replace("if (FindWindowW(className, className))",'if (std::getenv("VPN3_HIDDEN_PROBE") || FindWindowW(className, className))')
outputs=outputs.replace("namespace vpn3", "extern std::atomic<bool> tc3PeerLamp;\nnamespace vpn3",1)
outputs=outputs.replace("        publish(0, (gpio & 0x40u) != 0);", """        static const bool local=std::getenv("TC4_LINK_LOCAL")!=nullptr;
        static const bool right=std::getenv("TC4_LINK_SIDE") && *std::getenv("TC4_LINK_SIDE")=='2';
        publish(0, !right && (gpio & 0x40u) != 0);""")
outputs=outputs.replace("publish(1, (gpio & 0x20u) != 0);","publish(1, local ? tc3PeerLamp.load() : right && (gpio & 0x40u) != 0);")
rsp=rsp.replace("out/ps2_runtime.lib",compile_unit("vpn3_cabinet_outputs.cpp","#include <cstdlib>\n"+outputs)+"\nout/ps2_runtime.lib")
chap=dev/'chapters.cpp'
chapobj=work/'chapters.obj'
if not chapobj.exists() or chap.stat().st_mtime>chapobj.stat().st_mtime:
 sp.run(['cl','/nologo','/std:c++20','/O2','/EHsc','/MD','/c',str(chap),'/Fo'+str(chapobj)],check=True)
rsp+='\n'+str(chapobj)+'\n'
from runtime import runtime,jvs
rsp=rsp.replace("out/ps2_runtime.lib",compile_unit("ps2_runtime.cpp",runtime())+"\nout/ps2_runtime.lib")
from dvd import device
memory="native/ps2/ps2xIOP/src/emulator/core/iop_memory.cpp"
body=Path(memory).read_text().replace('#include "arcade_ata_probe.h"',device())
rsp=rsp.replace("out/ps2_iop.lib",compile_unit("iop_memory.cpp",jvs(body))+"\nout/ps2_iop.lib")
rsp=rsp.replace("/LTCG","/LTCG:incremental /LTCGOUT:"+str(work/"tc3.iobj"))
(work/'link.rsp').write_text(rsp)
sp.run(['link','/NOLOGO','@'+str(work/'link.rsp')],check=True)

