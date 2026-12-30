"""Local build stage. Contains no game, firmware or generated guest code."""
import os, sys, struct, hashlib, subprocess, shutil, zipfile, ctypes
from pathlib import Path
here=Path(__file__).resolve().parent
sys.path.insert(0,str(here))
if not (here/'media.py').exists():sys.path.insert(0,str(here.parent))
from media import cards, identify, dvd_info, DVDS, card_sha1, MAME_RAW, SETS, DVD_DATA, DVD_SIZE, candidates, roots, chd_header, sevenzip

def say(p,msg): print(f'{p}|{msg}',flush=True)
def firmware(path):
    if path.suffix.lower()=='.7z':
        return next((data for _,data in sevenzip(path,bios=True)),b'')
    if path.suffix.lower()=='.zip':
        with zipfile.ZipFile(path) as z:
            for a in z.infolist():
                if a.file_size==2097152 and Path(a.filename).name.lower()=='r27v1602f.7d':
                    return z.read(a)
    elif path.stat().st_size==2097152:return path.read_bytes()
    return b''
def rom(data,start):
    pos=0
    files={}
    for off in range(start,len(data)-15,16):
        name,_,size=struct.unpack_from('<10sHI',data,off)
        name=name.partition(b'\0')[0].decode('ascii')
        if not name:return files
        if pos+size>len(data):break
        files[name]=data[pos:pos+size]
        pos=(pos+size+15)&~15
    raise ValueError('Invalid ROM directory')
def disk(src):
    failures=[]
    for f in candidates(src,True):
        try:
            if f.suffix.lower()=='.iso':
                if f.stat().st_size!=DVD_SIZE:raise ValueError('Unexpected ISO size')
                if dvd_info(f).split()[-1]!=DVD_DATA:raise ValueError('Unrecognized ISO')
            else:
                h=chd_header(f)
                if h[84:104].hex() not in DVDS and h[64:84].hex()!=DVD_DATA:raise ValueError('Unrecognized CHD')
            say(14,'Found '+f.name)
            return f
        except (ValueError,OSError) as e:
            if len(failures)<3:failures.append(f.name+' '+str(e))
    raise ValueError('TST1 DVD0 not found. '+' / '.join(failures))

def check_metadata(file,h):
    offset=int.from_bytes(h[48:56],'big')
    records=[]
    seen=set()
    while offset:
        if offset<124 or offset in seen or len(seen)>=128:raise ValueError('Invalid CHD metadata chain')
        seen.add(offset)
        file.seek(offset)
        entry=file.read(16)
        length=int.from_bytes(entry[5:8],'big')
        if len(entry)!=16 or length>1048576:raise ValueError('Invalid CHD metadata')
        data=file.read(length)
        if len(data)!=length:raise ValueError('Incomplete CHD metadata')
        if entry[4]&1:records.append(entry[:4]+hashlib.sha1(data).digest())
        offset=int.from_bytes(entry[8:16],'big')
    if hashlib.sha1(h[64:84]+b''.join(sorted(records))).digest()!=h[84:104]:
        raise ValueError('CHD metadata checksum failed')

def copy_dvd(dvd,app):
    say(16,'Copying and verifying every DVD sector')
    iso=app/'tst1dvd0.iso'
    if dvd.suffix.lower()=='.iso':
        shutil.copyfile(dvd,iso)
        if dvd_info(iso).split()[-1]!=DVD_DATA:raise ValueError('ISO checksum failed')
        return
    copied=app/'tst1dvd0.chd'
    shutil.copyfile(dvd,copied)
    h=chd_header(copied)
    raw=h[64:84]
    logical=int.from_bytes(h[32:40],'big')
    size=int.from_bytes(h[56:60],'big')
    if raw.hex()!=DVD_DATA and h[84:104].hex() not in DVDS:raise ValueError('DVD changed during import')
    if raw.hex()==DVD_DATA and logical!=DVD_SIZE:raise ValueError('Incorrect DVD length')
    with copied.open('rb') as file:check_metadata(file,h)
    dll=ctypes.CDLL(str(app/'chdr.dll'))
    chd=ctypes.c_void_p()
    # Relative ASCII filename works with libchdr's narrow Windows fopen.
    path=copied.name if Path.cwd()==app else str(copied)
    if dll.chd_open(os.fsencode(path),1,None,ctypes.byref(chd)):raise ValueError('Cannot open DVD CHD')
    digest=hashlib.sha1()
    stream=None
    try:
        # Runtime expects DVD unit bytes. Normalize legacy raw/HD sector units.
        if int.from_bytes(h[60:64],'big')!=2048:stream=iso.open('xb')
        buf=ctypes.create_string_buffer(size)
        view=memoryview(buf).cast('B')
        for block in range((logical+size-1)//size):
            if dll.chd_read(chd,block,buf):raise ValueError(f'CHD read error at block {block}')
            chunk=view[:min(size,logical-block*size)]
            digest.update(chunk)
            if stream:stream.write(chunk)
    finally:
        dll.chd_close(chd)
        if stream:stream.close()
    if digest.digest()!=raw:raise ValueError('DVD data checksum failed. Check your original CHD.')
    if stream:copied.unlink()
    say(16,f'Verified {logical//2048} DVD sectors. Data SHA1 {digest.hexdigest()}')

def locate_bios(src,bios):
    files=[bios] if bios else [d/name for root in roots(src) for d in (root,root/'sys246',root/'bios',*(root/x for x in SETS.values())) for name in ('sys246.zip','sys246.7z','r27v1602f.7d',*(s+e for s in SETS.values() for e in ('.zip','.7z')))]
    for f in files:
        if not f.is_file():continue
        try:fw=firmware(f)
        except (OSError,zipfile.BadZipFile,RuntimeError,NotImplementedError):continue
        if hashlib.sha256(fw).hexdigest()=='8eb8f4d963dde4659de4fbb6eca870077f9af59a9100e8eecd59ec836ff79fae':
            say(13,'Verified System 246 BIOS in '+f.name)
            return fw
    raise ValueError('Select the System 246 BIOS r27v1602f.7d, ZIP or 7z.')

def read(src,bios,status=None):
    if not src.is_dir():raise ValueError('Choose the folder containing your card and DVD.')
    fw=locate_bios(src,bios)
    biosfiles=rom(fw,fw.index(b'ROMDIR\0\0\0\0')-16)
    dvd=disk(src)
    boards={}
    errors=[]
    recognized=[]
    for name,data in cards(src):
        try:v,files=identify(data)
        except (ValueError,IndexError) as err:
            match=next((v for v,sha in MAME_RAW.items() if sha==card_sha1(data)),None)
            msg=(f'MAME TST{match} ' if match else '')+str(err)
            errors.append(msg)
            print('Skipped',name,msg,flush=True)
            continue
        if v in boards:continue
        sha=card_sha1(data)
        say(15,f'TST{v}  {SETS[v]}  '+('MAME' if sha==MAME_RAW[v] else 'compatible')+'  '+sha)
        recognized.append(f'TST{v}'+(' (MAME)' if sha==MAME_RAW[v] else ' (compatible)'))
        boards[v]=files
    if not boards:
        hint=errors[0] if errors else 'For 7z, install 7-Zip or unpack first.'
        raise ValueError('No supported TST1 A10, TST2 A9 or TST3 A9 card. '+hint)
    if status is not None:
        check='Verified BIOS and DVD. Cards found '+', '.join(recognized)+'.'
        if errors:check+=' Skipped '+str(len(errors))+' unsupported card(s).'
        say(15,check.replace('Verified BIOS and DVD. ',''))
        status.append(check)
    return boards,biosfiles,dvd
def writeboard(base,files,bios):
    for sub in ('mc0','mc1','rom0'):(base/sub).mkdir(exist_ok=True,parents=True)
    keep=set('ACATA ACCDVD ACCDVDE ACCORE ACFLASH ACFPGALD ACJV ACJVLD ACLOAD ACMEM ACMEME ACRAM ACSRAM ACTIMER ACUART boot.bin FPGA ILDRV ILINK ILSOCK IOCDVDAC IOPMAIN IOPRP214A IOPRP234A JVFIRM LIBSD MCMANAC PADMAN PS2AC01 PS2AC02 PS2AC03 SDRDRV TC3GAME TC3LOAD title.txt'.split())
    keep.update(f'TC3DATA{i}' for i in range(10))
    for name,data in files.items():
        if name not in keep:continue
        with (base/'mc0'/name).open('xb') as f:f.write(data)
    for name in ('DAEMON','MCMANO','ROMVER','SIO2MAN','MCMAN'):(base/'rom0'/name).write_bytes(bios[name])
    io=rom(files['IOPRP234A'],0)
    for name in ('FILEIO','IOMAN'):(base/'rom0'/name).write_bytes(io[name])
    data=files['TC3LOAD']
    kernel=bios['KERNEL']
    elf=bytearray(data+kernel)
    struct.pack_into('<H',elf,44,5)
    struct.pack_into('<8I',elf,180,1,len(data),0,0,len(kernel),len(kernel),4,16)
    (base/'TC3.elf').write_bytes(elf)
def install(src,bios):
    result=[]
    boards,fw,dvd=read(src,bios,result)
    if '--inspect' in sys.argv:return
    app=here.parent
    if not (app/'TC3.exe').is_file() or not (here/'tools/ps2_recomp.exe').is_file():raise RuntimeError('Run from Setup')
    if shutil.disk_usage(app).free<dvd.stat().st_size+5*1024**3:raise ValueError('Allow at least 8 GB of free space.')
    copy_dvd(dvd,app)
    if '--check' in sys.argv:
        say(99,result[0])
        return
    if 2 not in boards:(app/'rom0').mkdir(exist_ok=True)
    for j,(n,files) in enumerate(sorted(boards.items())):
        dest=app if n==2 else app/f'TST{n}'
        writeboard(dest,files,fw)
        if 2 not in boards and j==0:shutil.copytree(dest/'rom0',app/'rom0',dirs_exist_ok=True)
        say(17+int(j*72/len(boards)),f'Compiling TST{n} on this PC. This can take several minutes.')
        env=dict(os.environ,TC3_BUILD_SET=str(n),TC3_JOBS='2',PATH=os.pathsep.join([str(app),str(Path(os.environ['SystemRoot'])/'System32'),os.environ['SystemRoot']]))
        subprocess.run([sys.executable,'-E','-s','-B',here/'build.py'],env=env,cwd=app,creationflags=subprocess.CREATE_NO_WINDOW,check=True)
        if (dest/'tc3-guest.dll').stat().st_size<1000000:raise ValueError('Incomplete build')
        shutil.rmtree(app/'build')
    say(96,'Installed '+', '.join('TST'+str(n) for n in sorted(boards)))
if __name__=='__main__':
    try:install(Path(sys.argv[1]),Path(sys.argv[2]) if sys.argv[2] else None)
    except Exception as e:
        print('ERROR|'+str(e),flush=True)
        raise
