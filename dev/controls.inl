// Solo practice never carries across sessions or rewrites a result timer.
static std::atomic<bool> tc3HoldTime{false};
extern "C" bool tc3Timer(int state){
    if(state>=0 && !std::getenv("TC4_LINK_ID"))tc3HoldTime.store(state!=0);
    return tc3HoldTime.load();
}
// The same physical gun drives normal and right-cabinet Solo.
static bool tc3Pedal(bool down,bool invert,bool live,bool enabled){
    return enabled && (down != (invert && live));
}
static void tc3RequestWeapon(bool pressed){
    if(pressed && tc4Playing.load())tc4NextWeapon.store(true);
}
// The TC3 player task runs for both tracks. Set the native change request
// only for the local player immediately before its regular equipment update.
// The guest owns the animation, weapon flags, inventory and partner sync.
extern "C" void tc3Weapon(unsigned char* ram,unsigned task,unsigned delta){
    if(!tc4NextWeapon.load() || task<0x100000 || task>0x4000000-40)return;
    const unsigned p=0x187d010-delta;
    auto read=[&](unsigned at){unsigned v;std::memcpy(&v,ram+at,4);return v;};
    if(read(task+36)!=p || read(p+84)!=0x187ce78-delta || read(0x187ce9c-delta)!=p)return;
    if(!tc4NextWeapon.exchange(false))return;
    const unsigned state=read(0x1df5674-delta),hp=read(0x187cec0-delta),slot=read(p+32);
    if((state&0xc100)!=0x100 || !hp || hp>9 || slot>=4 || read(p+36)>9)return;
    const unsigned flags=read(p);
    if((flags&0xf000000)!=(0x1000000u<<slot))return;
    const unsigned request=flags|0x2000;
    std::memcpy(ram+p,&request,4);
    if(std::getenv("TC3_QA_CONTROLS_TEST"))
        std::fprintf(stderr,"[controls] request slot=%u flags=%x\n",slot,flags);
}
