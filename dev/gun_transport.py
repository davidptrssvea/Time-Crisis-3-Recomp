"""Build the TC3 input DLL without editing the shared TC4 checkout."""
from translate import repo,root,work,sp
link=repo/'system256/tc4-link'

def source():
    s=(link/'cabinet_input.inl').read_text()
    # Apply orientation before converting a desktop report to a client pixel.
    # This also handles a single cabinet and the dual-device Solo diagnostic.
    a=s.index('        if(seat.absolute && link.owners)')
    b=s.index('        if(raw==3',a)
    block=s[a:b].replace(' && link.owners','').replace('static const auto axes=std::getenv("TC4_GUN_AXES");',
        '''const char* axes=std::getenv(testSeat==1?"TC3_TEST_AXES2":"TC4_GUN_AXES");''')
    s=s[:a]+block+s[b:]
    # Reuse the board's assignments in the dual preview. A single gun can
    # play without a stored pair or its partner. Skip all profile I/O in QA.
    s=s.replace('if(soloGun)\n            file=sinden?"../link-local-1/sinden-pair.bin":"../link-local-1/raw-pair.bin";',
        '''if(twoHere && guns)
            file=sinden?"sinden-pair.bin":"raw-pair.bin";''')
    s=s.replace('loadPair(file);','loadPair(std::getenv("VPN3_HIDDEN_PROBE")?nullptr:file);')
    s=s.replace('if(!sinden)return device;', 'if(!guns)return device;')
    # Do not let a touchscreen reserve the solo gun on the first hover.
    s=s.replace('soloGun=soloProfile && guns && !link.owners;', 'soloGun=guns && !pair;')
    s=s.replace('if(pair && click)pending', 'if((pair || soloGun) && click)pending')
    s=s.replace('if(soloGun && !pair && !saved[0] && !click){', '''if(soloGun && !pair && !saved[0] && !click &&
           (!pending.contains(device) || GetTickCount64()-pending.at(device)>1200)){''')
    return s

def gyro():
    s=(link/'gyro_backend.inl').read_text()
    s=s.replace('return std::filesystem::path(path).parent_path()/L"system256"/(seat?L"gyro-p2.ini":L"gyro-p1.ini");',r"""
    const wchar_t* card=_wgetenv(L"TC3_SET");
    const auto board=card && !wcscmp(card,L"TST1")?L"TST1":card && !wcscmp(card,L"TST3")?L"TST3":L"TST2";
    auto home=std::filesystem::path(path).parent_path();
    if(std::getenv("VPN3_HIDDEN_PROBE")){
        if(!std::getenv("VPN3_CAPTURE_DIR"))return {};
        home=std::filesystem::path(_wgetenv(L"VPN3_CAPTURE_DIR"));
    }
    return home/L"profiles"/board/(seat?L"gyro-p2.ini":L"gyro-p1.ini");""")
    assert 'L"profiles"/board/' in s
    return s.replace('const auto dst=file(index);',"""const auto dst=file(index);
        if(dst.empty())return;
        std::error_code ec;
        std::filesystem::create_directories(dst.parent_path(),ec);
        if(ec)return;""")

def transport():
    return (link/'transport.cpp').read_text().replace('#include "cabinet_input.inl"',source()).replace('#include "gyro_backend.inl"',gyro())

def build():
    body=transport()
    obj=work/'tc3link.obj'
    src=work/'tc3link.cpp'
    target=root/'tc3link.dll'
    lib=work/'tc3link.lib'
    if (not target.exists() or not lib.exists() or not src.exists() or src.read_text()!=body or
        any(p.stat().st_mtime>target.stat().st_mtime for p in [src,*link.glob('*.inl'),*link.glob('*.h')])):
        src.write_text(body)
        libs='kernel32 user32 gdi32 winmm imm32 ole32 oleaut32 version uuid advapi32 setupapi shell32 dinput8 xinput'
        sp.run(['cl','/nologo','/O2','/MD','/std:c++20','/EHsc','/utf-8','/LD',
                '/I'+str(link),'/I'+str(repo/'out/SDL3-3.4.22/include'),'/I'+str(link.parent/'ps2xRuntime/include'),
                '/Fo'+str(obj),str(src),str(repo/'out/sdln/SDL3-static.lib'),
                *[n+'.lib' for n in libs.split()],'/link','/OUT:'+str(target),'/IMPLIB:'+str(lib)],cwd=work,check=True)
    return str(lib)
if __name__=='__main__':build()
