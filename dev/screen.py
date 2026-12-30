from translate import *

def graphics(host,rsp,compile_unit):
 # Generate project-local translation units. No TC4 source is modified.
 state=Path("native/pcsx2/pcsx2/GS/GSState.cpp").read_text()
 mask="const u64 r_masked = r->U64 & XYOFFSET_REG_MASK;"
 if state.count(mask)!=1:raise RuntimeError("Cannot locate GS XYOFFSET handler")
 state=state.replace(mask, """// TC3 alternates the CRT field origin by 8/16 pixel. Map only the
	// displaced 640x448 (film) and 640x224 (game) screen origins to
	// progressive coordinates before scissoring and vertex expansion.
	// Keep offscreen targets, camera movement and display timing intact.
	const u64 origin = r->U64 & XYOFFSET_REG_MASK;
	const u64 r_masked = (origin == 0x720800006c00ULL || origin == 0x790800006c00ULL)
		? origin - (8ULL << 32) : origin;""")
 rsp=rsp.replace("out/kzgs.lib",compile_unit("GSState.cpp",state)+"\nout/kzgs.lib")
 renderer=Path("native/pcsx2/pcsx2/GS/Renderers/Common/GSRenderer.cpp").read_text()
 renderer=renderer.replace('if(tc4wide::wideOutput()) return 16.f/9.f;', 'if(tc4wide::wideOutput()) return tc3DisplayAspect();').replace('if(tc4wide::wideOutput()) targetAr=16.f/9.f;', 'if(tc4wide::wideOutput()) targetAr=tc3DisplayAspect();')
 rsp=rsp.replace("out/kzgs.lib",compile_unit("GSRenderer.cpp",'extern "C" float tc3DisplayAspect();\n'+renderer)+"\nout/kzgs.lib")
 s='extern "C" float tc3ScreenScale();\n'+Path("native/pcsx2/pcsx2/GS/Renderers/DX11/GSDevice11.cpp").read_text()
 sig='void GSDevice11::RenderHW(GSHWDrawConfig& config)\n{'
 a=s.index(sig)
 b=s.index("void GSDevice11::SubmitTC4Draw",a)
 s=s[:a]+(dev/'edge.inl').read_text()+sig+'\n'+(dev/'draw.inl').read_text()+'\n    SubmitTC4Draw(config);\n}\n'+s[b:]
 rsp=rsp.replace("out/kzgs.lib",compile_unit("GSDevice11.cpp",s)+"\nout/kzgs.lib")
 host=host.replace('unsigned tc3Gp=0;', 'bool tc3IsWide(); float tc3ScreenScale(); unsigned tc3Gp=0;')
 assert host.count('        if(tc3::pair.map)')==1
 host=host.replace('        if(tc3::pair.map)',(dev/'camera.inl').read_text()+'\n        if(tc3::pair.map)')

 # Reuse the TC4 cubic scaler, cache and exact RGBA check, with TC3's
 # own atlas dimensions and hashes. No shared override or dump folder.
 ui=Path('system256/royale/tc4_ui.cpp').read_text()
 ui=ui.replace('#include "tc4_ui_ids.inl"',(dev/'hud.inl').read_text())
 a=ui.index('    const bool standardSize=',ui.index('void uploaded('))
 b=ui.index('    for(auto& sheet:sheets)',a)
 c=ui.index('    if(discover ||',b)
 d=ui.index('\n}',c)
 ui=ui[:a]+'''    if(!enabled.load(std::memory_order_relaxed) || w<32 || h<32 || w>128 || h>128)return;
    uint32_t sample=0;
    memcpy(&sample,pixels+pitch*9+4*9,4);
'''+ui[b:c]+ui[d:]
 a=ui.index('void prepare(')
 b=ui.index('ID3D11ShaderResourceView* lookup(',a)
 ui=ui[:a]+'''void prepare(ID3D11Device*) {
    const char* hd=std::getenv("VPN3_HD_UI");
    enabled.store(hd && *hd=='1');
    prepared=true;
}
'''+ui[b:]
 ui=ui.replace('[TC4 UI]','[TC3 HD]').replace('w==512 && h==32','w<=128 && h<=128').replace('sheet.height,false,sheet.view','sheet.height,sheet.width>=128,sheet.view')
 rsp,n=re.subn(r'out\\host-tc4_ui-\w+.obj',lambda m:compile_unit("tc4_ui.cpp",ui),rsp)
 assert n==1
 return host,rsp
