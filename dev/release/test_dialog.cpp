#include <algorithm>
#include <atomic>
#include <cassert>
#include <cstdio>
#include "../mixer.inl"
int main(){
    using namespace tc3mix;
    unsigned cases=0;
    for(unsigned delta:{0u,0xc00u,0x2b00u}){
        for(unsigned cue:{0u,0x7117bu,0x711fbu,0x711fcu,0x711fdu,0x711feu,0x711ffu,0x71200u,0x7118eu}){
            tc3MixScene(cue,delta);
            for(unsigned slot=0;slot<24;slot++){
                for(unsigned address:{0x04d68u,0x68da8u,0x68da7u,0x4a528u,0x654a8u,0x2808u,0x22208u}){
                    const bool film=delta!=0x2b00 && (cue==0x711fc || cue==0x711ff);
                    const bool expected=film && ((address==0x04d68 && slot>=3 && slot<=6) ||
                        (address==0x68da8 && slot>=15 && slot<=17));
                    assert(dialogue.keyOn(slot,address)==expected);
                    assert(!dialogue.silent(0,slot));
                    assert(dialogue.silent(1,slot)==expected);
                    ++cases;
                }
            }
        }
    }
    tc3MixScene(0x711fc,0);
    assert(dialogue.keyOn(3,0x04d68) && dialogue.keyOn(15,0x68da8));
    tc3MixScene(0x711fd,0);
    assert(dialogue.silent(1,3) && dialogue.silent(1,15));
    assert(!dialogue.keyOn(3,0x04d68) && !dialogue.silent(1,3));
    assert(!dialogue.keyOn(15,0x68da8) && !dialogue.silent(1,15));
    std::printf("%u scene, channel and sample combinations passed. Both cabinets, TST1 bypass, tail and reuse verified.\n",cases);
}
