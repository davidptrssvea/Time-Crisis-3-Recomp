"""Read local TC3 cards without extracting zip members to disk."""
import hashlib,os,subprocess,zlib
from pathlib import Path
from zipfile import ZipFile, BadZipFile
from card import read_card

DEFAULT=Path.cwd()
SETS={1:'timecrs3',2:'timecrs3e',3:'timecrs3u'}
LOADER={
    '738827047343a17ff63e977310afd832af77b24a7aacd98e9f95c33d44bc6272':1,
    'b025691a8bd275553a4a834daba5fa2af22dd37fddc64bb684f31f963f2dc7c7':2,
    '35c08b7a7a18b52963072d8bdbf00d5252ce5d80f817a8ca668872ba7e95986d':3,
}
def card_member(name):
    return name.endswith(('.ps2','.bin')) or name in (f'tst{i}vera.ic002' for i in SETS)

def sevenzip(source,bios=False):
    # Extract selected card bytes to stdout. Never use member names as output paths.
    exe=Path(os.environ.get("ProgramW6432","C:/Program Files"))/"7-Zip/7z.exe"
    if not exe.is_file():
        print('7-Zip saknas',source)
        return
    archive=str(source.resolve())
    listing=subprocess.run([exe,'l','-slt','-ba','-sccUTF-8','-p-',archive],
                creationflags=subprocess.CREATE_NO_WINDOW,capture_output=True,encoding='utf-8',errors='replace',stdin=subprocess.DEVNULL)
    if listing.returncode:
        print('Kan inte lista',archive)
        return
    for block in listing.stdout.split('\n\n'):
        fields=dict(line.split(' = ',1) for line in block.splitlines() if ' = ' in line)
        member=fields.get('Path','')
        name=Path(member).name.lower()
        if bios:
            if fields.get('Size')!='2097152' or name!='r27v1602f.7d':continue
        elif fields.get('Size') not in ('8388608','8650752') or not card_member(name):continue
        with subprocess.Popen([exe,'x','-so','-spd','-p-',archive,'--',member],
                creationflags=subprocess.CREATE_NO_WINDOW,stdin=subprocess.DEVNULL,stdout=subprocess.PIPE,stderr=subprocess.DEVNULL) as child:
            data=child.stdout.read(8650753)
            if len(data)>8650752:
                child.kill()
                continue
            if child.wait()==0 and len(data)==int(fields['Size']):
                yield str(source)+' / '+name,data

def roots(source):
    # Stay inside the selected tree. Don't recurse through an entire emulator library.
    for root in (source,source/'roms'):
        if root.is_dir():yield root

def candidates(source,dvd=False):
    if source.is_file():
        yield source
        return
    suffixes=('.iso','.chd') if dvd else ('.zip','.7z','.ps2','.bin','.ic002')
    for root in roots(source):
        folders=[root]
        if dvd:folders.extend([root/'chd',root/'chds'])
        for folder in folders:
            for d in [folder,*(folder/s for s in SETS.values())]:
                if not d.is_dir():continue
                names=sorted(p for p in d.iterdir() if p.suffix.lower() in suffixes)
                def priority(p):
                    n=p.stem.lower()
                    return n in SETS.values() or n.startswith(('timecrs3','tst1','tst2','tst3','nm00012','time crisis 3','tc3'))
                # Keep custom names for small standalone imports.
                for path in sorted(names,key=lambda p:not priority(p)):
                    if len(names)>64 and not priority(path) and path.suffix.lower()!='.ps2':continue
                    if path.is_file():yield path

def cards(source):
    source=Path(source)
    if source.is_dir():
        for path in candidates(source):
            try:yield from cards(path)
            except (OSError,ValueError) as err:print("Skipped",path,err)
        return
    if source.suffix.lower()=='.7z':
        yield from sevenzip(source)
    elif source.suffix.lower()=='.zip':
        try:
            z=ZipFile(source)
        except BadZipFile:
            print(f'Ogiltig zip {source}')
            return
        with z:
            for info in z.infolist():
                name=Path(info.filename).name.lower()
                if info.file_size in (8388608,8650752) and card_member(name):
                    try:
                        yield str(source)+' / '+name,z.read(info)
                    except (BadZipFile,RuntimeError,NotImplementedError,zlib.error,EOFError) as exc:
                        print(source,name,exc)
    elif source.suffix.lower() not in ('.chd','.iso') and source.stat().st_size in (8388608,8650752):
        yield str(source),source.read_bytes()

def identify(data):
    files=read_card(data,True)
    digest=hashlib.sha256(files['TC3LOAD']).hexdigest()
    version=LOADER.get(digest)
    if not version:raise ValueError(f'Unsupported TC3LOAD SHA256 {digest}')
    for i in range(3):
        if len(files.get('TC3DATA'+str(i),b''))!=512000:raise ValueError('Ofullständig scenbank')
    return version,files

def find_card(source,version):
    for name,data in cards(source):
        try:
            v,files=identify(data)
        except (ValueError,IndexError):
            continue
        if version==v:
            print(f'TST{v} ({SETS[v]})  {name}')
            return files
    raise ValueError(f'Ingen kompatibel TST{version} i {source}')

# SHA-1 fields from MAME namcops2.cpp, ROM_START(timecrs3, timecrs3e, timecrs3u).
MAME_RAW={1:'b3d3547f5aac402da2fe76ef51dca3841a982a5e',
          2:'a0a7ca028518cb7399c96fc03b2a0815d5b805a7',
          3:'c7a24679677b46fd35aac1210a333ce0f0076bc6'}
DVDS={'f8a447d9a4224282516bea590f5217c751bdc4ae':'MAME tst1dvd0',
      'aab940b2c8b9cafef85fefe311376eda5b85fe80':'NM00012 TST1 DVD0'}

def card_sha1(data):
    if len(data)==8650752:
        data=b''.join(data[i:i+512] for i in range(0,len(data),528))
    return hashlib.sha1(data).hexdigest()

DVD_DATA='9823d705d6f41acdd4e73dcf8cc08b6ae0810267'
DVD_SIZE=3178233856

def chd_header(path):
    with path.open('rb') as f:h=f.read(124)
    if len(h)!=124 or h[:8]!=b'MComprHD' or int.from_bytes(h[8:12],'big')!=124 or int.from_bytes(h[12:16],'big')!=5:
        raise ValueError('Expected CHD v5')
    unit=int.from_bytes(h[60:64],'big')
    hunk=int.from_bytes(h[56:60],'big')
    size=int.from_bytes(h[32:40],'big')
    if unit not in (1,512,2048) or not 2048<=hunk<=1048576 or hunk%2048 or size%2048 or not 1000000000<=size<=9000000000:
        raise ValueError('Invalid DVD sector layout')
    if h[104:]!=bytes(20) or path.stat().st_size<100000000:
        raise ValueError('Parent-dependent or truncated CHD')
    return h

def dvd_info(path):
    if path.suffix.lower()=='.iso':
        size=path.stat().st_size
        if size!=DVD_SIZE:raise ValueError('Unexpected ISO size')
        with path.open('rb') as f:sha=hashlib.file_digest(f,'sha1').hexdigest()
        label='NM00012 TST1 DVD0' if sha==DVD_DATA else 'unrecognized ISO'
        return f'{label}  {size//2048} sektorer  SHA1 {sha}'
    h=chd_header(path)
    sha=h[84:104].hex()
    label=DVDS.get(sha,'NM00012 repack' if h[64:84].hex()==DVD_DATA else 'unknown')
    return f"{label}  {int.from_bytes(h[56:60],'big')} B/block  SHA1 {sha}"

if __name__=='__main__':
    import sys
    source=Path(sys.argv[1]) if len(sys.argv)>1 else DEFAULT
    if not source.exists():sys.exit(f'Saknas {source}')
    matches=0
    paths=candidates(source,True)
    for path in paths:
        if path.suffix.lower() not in ('.chd','.iso'):continue
        try:
            info=dvd_info(path)
            print(path.name,info)
            if not info.startswith(('unknown','unrecognized')):matches+=1
        except ValueError as exc:
            print(path,exc)
    for name,data in cards(source):
        try:
            v,_=identify(data)
            label='MAME ic002' if card_sha1(data)==MAME_RAW[v] else 'känd TC3LOAD'
            print(f'TST{v} ({SETS[v]}, {label})  {name}')
            matches+=1
        except ValueError as exc:
            print(name,exc)
    if not matches:sys.exit('Inga kompatibla filer hittades')
