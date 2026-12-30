from pathlib import Path
import struct,sys,os,re,tomllib,json,subprocess as sp
dev=Path(__file__).resolve().parent
root=dev.parent
os.chdir(root)
tc=root/"base"
repo=tc
if (dev/'tools/ps2_recomp.exe').is_file():repo=dev
version=int(os.environ.get("TC3_BUILD_SET","2"))
end,liboffset,tailoffset,film={1:(0x26c198,-0x2c0,-0x2650,0x1488dc),2:(0x26e878,0,0,0x1488ec),3:(0x26de48,-0x80,-0xa30,0x14884c)}[version]
base=root if version==2 else root/f"TST{version}"
work=root/"build" if version==2 else root/"build"/f"TST{version}" 
gen=work/"gen"
gen.mkdir(exist_ok=True,parents=True)
if __name__=='__main__':
 d=bytearray((base/"mc0/TC3LOAD").read_bytes())
 # The card labels both data and instructions executable. Limit static discovery to code.

 sh=struct.unpack_from('<I',d,32)[0]
 struct.pack_into('<I',d,sh+40*4+20,end-0x100000)
 (work/'analysis.elf').write_bytes(d)
 cfg=(dev/('tc3.toml' if version==2 else f'tst{version}.toml')).read_text()
 g=tomllib.loads(cfg)['general']
 stubs=g['stubs']+['sceSifGetSreg@0x0021D530','sceSifSetSreg@0x0021D548','sceSifFreeIopHeap@0x002223A8']
 stubs[-3:]=[x.split('@')[0]+'@0x%08X'%(int(x.split('@')[1],16)+liboffset) for x in stubs[-3:]]
 stubs=[x for x in stubs if not x.lstrip("_").startswith(("sceSd","sceMpeg","sceIpu","sceDmaPutStallAddr"))]
 # Seed indirect calls, including callbacks stored as data.
 words=struct.unpack_from('<%dI'%((len(d)-256)//4),d,256)
 def code(a):
  if not (0x100000<=a<end and a%8==0):return False
  i=(a-0x100000)//4
  return words[i]!=0 and (words[i]>>16==0x27bd or words[i+1]>>26==2 or words[i]>>26==2 or words[i]==0x3e00008 or any(words[i-k]==0x3e00008 and not any(words[i-k+2:i]) for k in range(2,7)))
 targets={a for a in words[(end-0x100000)//4:] if code(a)}
 for i,a in enumerate(words[:(end-0x100000)//4]):
  if a>>21==0x1e0 and 16<=a&65535<=46:
   for b in words[i+1:i+9]:
    if (b>>21)&31==(a>>16)&31 and b>>26 in (9,13,25):
     n=((a&65535)<<16)+(b&65535)-(65536 if b>>26!=13 and b&32768 else 0)
     if code(n) or (0x100000<=n<end and n%16==0 and words[(n-0x100000)//4]):targets.add(n)
     break
 # Include isolated callbacks with an EE stack prologue, including stage-specific effects.
 for a in range(0x100000,0x201000,16):
  i=(a-0x100000)//4
  if words[i]&0xffff8000==0x27bd8000 or (words[i] and any((words[i-j]==0x03e00008 or words[i-j]>>26==2) and not any(words[i-j+2:i]) for j in range(2,6))):
   targets.add(a)
 targets.update(a for a in words[(end-0x100000)//4:] if 0x100000<=a<end and a%16==0)
 targets.update([0x22c218+liboffset,0x22c228+liboffset,*[a+tailoffset for a in range(0x24f680,0x24f6c0,16)]])
 targets.update(int(x,16) for x in sys.argv[1:])
 targets.difference_update(int(x.split('@')[1],16) for x in stubs+g['entry_points'])
 print('extra entry points',len(targets),flush=True)
 cfg=re.sub(r'^input = .*$', 'input = "build/analysis.elf"',cfg,flags=re.M)
 cfg=cfg.replace('./output/', 'build/gen/').replace('single_file_output = false','single_file_output = true\nlow_memory_mode = true\noutput_worker_threads = 3')
 cfg=re.sub(r'^stubs = \[.*?^\]',lambda m:'stubs = '+json.dumps(stubs),cfg,flags=re.M|re.S)
 cfg=cfg.replace('entry_points = [','entry_points = [\n'+''.join('"'+hex(a)+'",\n' for a in sorted(targets)))
 cfg=re.sub(r'^instructions = \[.*?^\]', 'instructions = []',cfg,flags=re.M|re.S)
 (work/'guest.toml').write_text(cfg.replace('build/',work.relative_to(root).as_posix()+'/'))
 program=repo/('tools' if repo==dev else 'out')/'ps2_recomp.exe'
 with open(work/'translate.log','wb') as l:sp.run([program,work/'guest.toml'],stdout=l,stderr=sp.STDOUT,check=True,creationflags=sp.CREATE_NO_WINDOW)
