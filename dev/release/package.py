"""Build the portable setup from host files and the existing audited TC4 toolchain."""
from pathlib import Path
import zipfile, shutil, hashlib, sys, os, json
root=Path(__file__).resolve().parents[2]
dev=root/'dev'
this=dev/'release'
tc=root/'base'
out=root/'release'
out.mkdir(exist_ok=True)
work=root/'build/distribution'
work.mkdir(exist_ok=True)
def toolset():
    with zipfile.ZipFile(tc/'installer/beta.zip') as tc4,zipfile.ZipFile(work/'toolchain.zip','w',zipfile.ZIP_DEFLATED,compresslevel=2) as z:
        for i in tc4.infolist():
            n=i.filename
            if n.startswith(('build/tools/','build/system256/guest-include/','app/python/')):
                dest='dev/'+n.split('/',1)[1]
                if n.endswith('ps2_recomp.exe'):assert tc4.read(n)==(tc/'out/ps2_recomp.exe').read_bytes()
                z.writestr(dest,tc4.read(n))
            elif n.startswith('app/licenses/') or n in ['app/'+x+'.dll' for x in ('msvcp140','msvcp140_atomic_wait','vcruntime140','vcruntime140_1','shaderc_shared')]:
                z.writestr(n[4:],tc4.read(n))
def sources(z):
    for n in ('card.py','build.py','tc3.toml','tst1.toml','tst3.toml'):z.write(dev/n,'dev/'+n)
    for n in ('media.py','translate.py'):
        s=(dev/n).read_text(encoding='utf-8')
        s=s.replace("Path('D:/Emulatorer/Time Crisis 3')","Path.cwd()").replace('Path("D:/TC4-Windows-Prototype")','dev')
        assert 'D:/' not in s
        z.writestr('dev/'+n,s)
    z.write(this/'prepare.py','dev/prepare.py')
    patch=(tc/'installer/make_guest.py').read_text().split('    # VCALLMSR')[1].split('    if func == "sub_0023FAE0')[0]
    z.writestr('dev/installer/make_guest.py','    # VCALLMSR'+patch+'    if func == "sub_0023FAE0')
def package():
    shutil.copyfile(work/'toolchain.zip',work/'payload.zip')
    with zipfile.ZipFile(work/'payload.zip','a',zipfile.ZIP_DEFLATED) as z:
        sources(z)
        z.write(this/'Font-Awesome.txt','Font-Awesome.txt')
        files=['chdr.dll','dxcompiler.dll','jpeg62.dll','libpng16.dll','libsharpyuv.dll','libwebp.dll','z.dll','zstd.dll','TC3.exe','tc3link.dll']
        for n in files:z.write(root/n,n)
        for f in (root/'resources').rglob('*'):
            if f.is_file():z.write(f,f.relative_to(root))
        for n in ('Play Time Crisis 3.exe','TC3 Updates.exe','version.txt','TC3 Readme.txt'):z.write(work/n,n)
        assert not any(n.lower().endswith(('.iso','.chd','.ps2','.elf','-guest.dll','.ini','.7d','.sram')) or 'TC3LOAD' in n or 'TC3DATA' in n or 'time crisis 4' in n.lower() or '..' in n.split('/') for n in z.namelist() if n not in ('dev/python/Lib/_pyrepl/mypy.ini','dev/python/Lib/tomllib/mypy.ini'))
if __name__=='__main__':
    if 'tools' in sys.argv:toolset()
    if 'pack' in sys.argv:package()
