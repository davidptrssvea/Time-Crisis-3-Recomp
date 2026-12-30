"""Build the TC3 host and a local setup. No signing key or game media needed."""
from pathlib import Path
import zipfile,shutil,hashlib,subprocess as sp,sys,os
root=Path(__file__).resolve().parent
os.chdir(root)
base=root/'base'
if ' ' in str(root) or not str(root).isascii():sys.exit('Extract to a short ASCII path without spaces.')
if '--verify' in sys.argv:
    for row in Path('SOURCE-SHA256.txt').read_text(encoding='utf-8').splitlines():
        sha,name=row.split('  ',1)
        with Path(name).open('rb') as f:
            if hashlib.file_digest(f,'sha256').hexdigest()!=sha:sys.exit('Modified file '+name)
    print('Source manifest verified.',flush=True)
    sys.exit(0)
jobs=sys.argv[1] if len(sys.argv)>1 else '2'
if not jobs.isdecimal():sys.exit('Expected job count')
for k in ('TC3_BUILD_SET','TC3_BUILD_EXE'):os.environ.pop(k,None)
def run(*a):
    process=sp.run(a,creationflags=sp.CREATE_NO_WINDOW,stdout=sp.PIPE,stderr=sp.STDOUT)
    sys.stdout.buffer.write(process.stdout)
    sys.stdout.buffer.flush()
    process.check_returncode()
def py(*a):run(sys.executable,'-B',*a)
py('base/build_native.py','-j',jobs,*(['--resume'] if '--resume' in sys.argv else []))
with zipfile.ZipFile(base/'dependencies/windows.zip') as sdk:
    for n in sdk.namelist():
        if not n.startswith('app/') or '..' in n.split('/'):continue
        rel=n[4:]
        if not (rel.endswith('.dll') and '/' not in rel or rel.startswith(('resources/fonts/','resources/shaders/common/','resources/shaders/dx11/'))):continue
        p=root/rel
        p.parent.mkdir(parents=True,exist_ok=True)
        p.write_bytes(sdk.read(n))
        if rel=='resources/shaders/dx11/interlace.fx':
            (base/rel).parent.mkdir(parents=True,exist_ok=True)
            shutil.copyfile(p,base/rel)
    with zipfile.ZipFile(base/'installer/beta.zip','w',zipfile.ZIP_STORED) as z:
        for n in sdk.namelist():
            if n.startswith(('build/tools/','app/python/')) or n.endswith('.dll') and n.count('/')==1:z.writestr(n,sdk.read(n))
        for d,dest in [('installer/notices-review','app/licenses'),('system256/guest-include','build/system256/guest-include')]:
            for f in (base/d).rglob('*'):
                if f.is_file():z.write(f,dest+'/'+f.relative_to(base/d).as_posix())
        z.write(base/'out/ps2_recomp.exe','build/tools/ps2_recomp.exe')
py('dev/host.py')
py('dev/release/package.py','tools')
run('powershell.exe','-NoProfile','-NonInteractive','-File','dev/release/make.ps1','-Version','0.1.3')
print('Created a local build in release. No signed release manifest was generated.')
