// TC3 assigns groups of channels on the two SPU2 cores. The channels
// carrying the two halves of the BGM ring start at word 0x2c08 / 0x2808.
// System speech (sv) and enemy voices (ev) are in separate voice pools.
// Scaling must precede the dry-channel sum. At unity this keeps TC3's
// original integer sums, saturation and core-to-core routing bit exact.
namespace tc3mix {
    enum Bus : unsigned { Music, Voice, Effects };
    constexpr Bus route(unsigned core,unsigned channel) {
        if(core==1 && channel>=22)return Music;
        if((core==0 && channel<3) || (core==1 && (channel==1 || channel==2)))return Voice;
        return Effects;
    }
    // The A9 Stage 3-1 outro plays the same dialogue on the two cabinets.
    // The test route also inserts credits while cycling weapons. Only filter
    // these two common-bank cues. Do not pause the game voice or change I/O.
    struct Dialogue {
        std::atomic<bool> active{false};
        unsigned blocked=0; // core 1, owned by the SPU mixer
        void scene(unsigned raw,unsigned delta){
            const bool a9=delta==0 || delta==0xc00;
            active.store(a9 && (raw==0x711fc || raw==0x711ff),std::memory_order_relaxed);
        }
        bool keyOn(unsigned slot,unsigned addr){
            const unsigned bit=1u<<slot;
            blocked&=~bit;
            const bool credit=addr==0x04d68 && slot>=3 && slot<=6;
            const bool change=addr==0x68da8 && slot>=15 && slot<=17;
            if(!(credit || change) || !active.load(std::memory_order_relaxed))return false;
            blocked|=bit;
            return true;
        }
        bool silent(unsigned core,unsigned slot)const{
            return core==1 && (blocked & (1u<<slot));
        }
    };
    static Dialogue dialogue;
    struct Stereo {
        int l=0,r=0;
        void add(int x,int y){l+=x;r+=y;}
        int peak()const{return std::max(std::abs(l),std::abs(r));}
    };
    struct Levels {
        int gain[3];
        Stereo apply(unsigned bus,Stereo input)const{
            const int g=gain[bus];
            return g==100?input:Stereo{input.l*g/100,input.r*g/100};
        }
    };
    struct Meter {
        unsigned samples=0;
        int raw[3]{},scaled[3]{},film=0;
        void observe(unsigned bus,Stereo before,Stereo after){
            raw[bus]=std::max(raw[bus],before.peak());
            scaled[bus]=std::max(scaled[bus],after.peak());
        }
        void finish(unsigned core,int l,int r,const Levels& levels){
            film=std::max(film,Stereo{l,r}.peak());
            if(core && ++samples%48000==0){
                std::fprintf(stderr,"[mix] s=%u levels=%d,%d,%d raw=%d,%d,%d out=%d,%d,%d film=%d\n",
                    samples/48000,levels.gain[0],levels.gain[1],levels.gain[2],raw[0],raw[1],raw[2],scaled[0],scaled[1],scaled[2],film);
                for(unsigned i=0;i<3;i++)raw[i]=scaled[i]=0;
                film=0;
            }
        }
    };
}
extern "C" void tc3MixScene(unsigned raw,unsigned delta){tc3mix::dialogue.scene(raw,delta);}
