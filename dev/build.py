from translate import *
import shutil
from concurrent.futures import ThreadPoolExecutor
tuned='--optimized' in sys.argv
batch=work/('optimized' if tuned else 'native')
batch.mkdir(exist_ok=True)
headers=repo/'system256/guest-include'
compiler=tc/'tools/llvm-mingw/bin/x86_64-w64-mingw32-clang++.exe'
if repo==dev:compiler=dev/'tools/llvm-mingw/bin'/compiler.name
def write(name,s):
 p=batch/name
 if not p.exists() or p.read_text()!=s:p.write_text(s)
 return p
def run(args,log):
 with (batch/log).open('wb') as l:
  r=sp.run([compiler,*args],stdout=l,stderr=sp.STDOUT,cwd=batch,creationflags=sp.CREATE_NO_WINDOW)
 if r.returncode:
  print(log,(batch/log).read_text(errors='replace')[-1700:],flush=True)
  raise RuntimeError(log)
def compile_one(p):
 obj=batch/(p.stem+'.obj')
 if not obj.exists() or obj.stat().st_mtime<p.stat().st_mtime:
  run(['-std=gnu++20','-msse4.1',('-O2' if tuned else '-O1'),'-fno-exceptions','-funwind-tables','-I',headers,'-I',gen,'-c',p,'-o',obj],p.stem+'.log')
 return obj
api={'re':re}
fixes=(repo/'installer/make_guest.py').read_text().split('    # VCALLMSR')[1].split('    if func == "sub_0023FAE0')[0]
exec('def fix(code):\n    # VCALLMSR'+fixes+'    return code\n',api)
def registry():
 text=(gen/'register_functions.cpp').read_text()
 rows=re.findall(r'g_ps2RecompiledFunctionTable\[(\d+)\] = (\w+);',text)
 assert len(rows)==text.count('// 0x')
 code=text[:text.index('namespace {')]+"""
namespace {
 struct Mapping { unsigned slot; GuestFunction fn; };
 const Mapping entries[] = {
"""
 code+=''.join('{'+slot+','+fn+'},\n' for slot,fn in rows)
 code+="""};
 struct Init {
  Init(){ for (auto e: entries) g_ps2RecompiledFunctionTable[e.slot]=e.fn; }
 } init;
}
"""
 return write('registry.cpp',code)
def make():
 table=gen/'register_functions.cpp'
 pre,*parts=(gen/'ps2_recompiled_functions.cpp').read_text().split('// Function: ')
 print('parts',len(parts),flush=True)
 buckets={}
 routed=[]
 for part in parts:
  m=re.search(r'^void (\w+_0x([\da-fA-F]+))\(',part,re.M)
  assert m,part[:120]
  f=m[1]
  data=part
  # The film IRQ acknowledges D_STAT before this poll. Use the same channel
  # completion condition as the game's other path at 0x148d7c.
  if f"label_{film:x}:" in data:
   data=data.replace(f"label_{film:x}:", f"""label_{film:x}:
    if (!(READ32(0x1000d000u)&0x100u) &&
        (!GPR_U32(ctx,4) || !(READ32(0x1000b000u)&0x100u)))
        goto label_{film+88:x};""")
  if data!=part:routed.append(f)
  b=int(m[2],16)>>14
  buckets.setdefault(b,[]).append('// Function: '+data)
 
 print('adapted',routed,flush=True)
 for b,parts in sorted(buckets.items()):
  code=pre+''.join(parts)
  code=api['fix'](code).replace('throw std::runtime_error(', 'portableGuestError(')

  yield write(f'guest-{b:04x}.cpp',code)
 yield registry()
 yield headers/'guest_entry.cpp'
if __name__=='__main__':
 assert shutil.disk_usage(work).free>(3 if repo==dev else 12)*1024**3
 os.chdir(root)
 if not all((gen/x).is_file() for x in ('register_functions.cpp','ps2_recompiled_functions.cpp','ps2_recompiled_functions.h','ps2_recompiled_stubs.h')):
  sp.run([sys.executable,'-B',dev/'translate.py'],check=True)
 sources=list(make())
 print('units',len(sources),flush=True)
 with ThreadPoolExecutor(max_workers=int(os.environ.get("TC3_JOBS","3"))) as pool:
  objects=list(pool.map(compile_one,sources))
 rsp=write('link.rsp','\n'.join(f'"{item.name}"' for item in objects))
 run(['-shared','-static','-o',base/'tc3-guest.dll','@link.rsp'],'link.log')
 print('linked',flush=True)
