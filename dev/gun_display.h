#pragma once
// The synchronous pause presenter consumes this alongside TC4InputTest.
namespace tc3gun {
struct Prompt {
    bool gun=false,outputs=false,calibrated=false;
    int target=-1;
    float x=0,y=0;
    const char* text="";
};
inline Prompt prompt;
}
