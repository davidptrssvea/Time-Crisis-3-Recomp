"""TC3 sound output and optional callback measurements in hidden QA runs."""
def replace(s,old,new):
    if s.count(old)!=1:raise RuntimeError('Audio hook changed: '+old)
    return s.replace(old,new)

def attach_bridge(s):
    from pathlib import Path
    bridge=Path(__file__).with_name("bridge.inl").read_text()
    s=replace(s,"size_t Spu2FrameRing::pop(",bridge+"\nsize_t Spu2FrameRing::pop(")
    s=replace(s,"    if (m_starving && queued < m_prebuffer)",
              "    if (m_starving) tc3Gap.owner = nullptr;\n    if (m_starving && queued < m_prebuffer)")
    hook="    // Keep a reserve through short dips."
    s=replace(s,hook,'''    if (!m_targetLatency && !blend && read == oldRead && frames >= 240 && frames <= 1024) {
        const size_t used = tc3Gap.render(m_samples.data(),m_capacity,read,write,queued,out,frames);
        if (used) {
            m_readIndex.store((read + used) % m_capacity, std::memory_order_release);
            return frames;
        }
    } else tc3Gap.owner = nullptr;

    if (!m_targetLatency && !blend && queued < 4800 + tc3Margin.load(std::memory_order_relaxed)/2 &&
        frames >= 240 && frames <= 1024 && queued >= frames * 3 / 4)
    {
        int16_t window[2*1024];
        const size_t count = std::min(frames, queued);
        const size_t first = std::min(count, m_capacity - read);
        std::memcpy(window, m_samples.data() + 2*read, 2*first*sizeof(int16_t));
        if (first < count)
            std::memcpy(window + 2*first, m_samples.data(), 2*(count-first)*sizeof(int16_t));
        const size_t used = tc3Stretch(out, frames, window, queued);
        if (used) {
            m_readIndex.store((read + used) % m_capacity, std::memory_order_release);
            return frames;
        }
    }

'''+hook)
    return s

def configure(s):
    # TC3 master is a 0..100 control. At its default (70) reproduce the
    # previous 203% mix. Keep the two channels on the same soft limiter.
    s=replace(s,'vpn3::setting("VPN3_VOLUME_MASTER", 100, 0, 400)',
              'vpn3::setting("VPN3_VOLUME_MASTER", 70, 0, 100)')
    s=replace(s,'masterVolume().store(percent,','masterVolume().store(std::clamp(percent, 0, 100),')
    s=replace(s,'if (masterPercent != 100 && frames != 0u)','if (frames != 0u)')
    s=replace(s,'static_cast<float>(masterPercent) / 100.0f',
              'static_cast<float>(masterPercent * 29) / 1000.0f')
    # Apply the same knee across unity gain so raising the fader never
    # reduces a peak. Zero remains digital silence.
    s=replace(s,'if (masterGain > 1.0f && peak > knee)','if (peak > knee)')
    s=attach_bridge(s)
    # No host-device sleep in the EE/IOP scheduler. Retain the normal tempo
    # controller and the load reserve. Account for all rejected PCM explicitly.
    a=s.index('    // Pace only a producer')
    b=s.index('    bool started = false;',a)
    s=s[:a]+'''    Tc3BufferControl control;
    void queueTc4(const int16_t *pcm, size_t count)
    {
        if (ring.available()+count > normalLimit + control.extra &&
            std::all_of(pcm,pcm+2*count,[](int16_t v){return v==0;})) return;
        const size_t sent=ring.push(pcm,count);
        if (sent!=count) tc3Rejected.fetch_add(count-sent,std::memory_order_relaxed);
    }

'''+s[b:]
    s=replace(s,'m_impl->tempo->submit(samples, frames, queued,',
              '''const auto adjusted = m_impl->control.observe(g_deviceFrames.load(std::memory_order_relaxed),frames,queued);
        m_impl->tempo->submit(samples, frames, adjusted,''')
    s=replace(s,'m_impl->tempo->reset();','m_impl->tempo->reset(); m_impl->control={}; tc3Margin.store(0);')
    s=replace(s,'std::atomic<uint64_t> g_deviceFrames{0};','''std::atomic<uint64_t> g_deviceFrames{0};
    std::atomic<uint64_t> tc3Audible{0}, tc3Rejected{0};
    bool tc3Measure=false;
    std::FILE *tc3QaPcm=nullptr;''')
    s=replace(s,'SetAudioStreamCallback(stream, &fillHostAudio);','''tc3Measure = std::getenv("VPN3_HIDDEN_PROBE") && std::getenv("TC3_AUDIO_CHECK");
        if (tc3Measure && !tc3QaPcm) {
            // Hidden QA only. The application's master is muted downstream.
            const char *path=std::getenv("TC3_QA_PCM");
            if (path && *path) tc3QaPcm=std::fopen(path,"wbx");
        }
        SetAudioStreamCallback(stream, &fillHostAudio);''')
    s=replace(s,'g_deviceFrames.fetch_add(frames, std::memory_order_relaxed);','''if (tc3Measure) {
            const auto pcm = static_cast<const int16_t *>(buffer);
            if (tc3QaPcm) std::fwrite(pcm,4,frames,tc3QaPcm);
            uint64_t active=0;
            for (unsigned i=0; i<frames; ++i)
                active += (pcm[2*i]!=0 || pcm[2*i+1]!=0);
            tc3Audible.fetch_add(active, std::memory_order_relaxed);
        }
        g_deviceFrames.fetch_add(frames, std::memory_order_relaxed);''')
    s=replace(s,'return ring ? ring->latencyDroppedFrames() : 0u;',
              'return tc3Rejected.load(std::memory_order_relaxed) + (ring ? ring->latencyDroppedFrames() : 0u);')
    s+='''
extern "C" void tc3AudioReport(unsigned long long tick, unsigned scene, unsigned total,
                               unsigned game, unsigned pause, unsigned clock) {
    auto ring = g_activeRing.load(std::memory_order_acquire);
    std::fprintf(stderr,"[sound] tick=%llu scene=%x loops=%u game=%u pause=%u clock=%u pushed=%llu device=%llu active=%llu queue=%zu underruns=%llu drops=%llu stretches=%llu extended=%llu margin=%zu prolonged=%llu\\n",
        tick,scene,total,game,pause,clock,spu2AudioPushedFrames(),g_deviceFrames.load(),tc3Audible.load(),
        ring ? ring->available() : size_t(0),spu2AudioUnderruns(),spu2AudioLatencyDroppedFrames(),tc3Bridges.load(),tc3StretchedFrames.load(),tc3Margin.load(),tc3LongBlocks.load());
}
'''
    return s

def spu2(s):
    s=replace(s,"        m_cores = {};", "        m_cores = {};\n        tc3mix::dialogue.blocked=0;")
    s=replace(s,"            voice.phase = Phase::Attack;",r"""            const bool blocked=&core==&m_cores[1] && tc3mix::dialogue.keyOn(i,voice.startAddress);
            if(std::getenv("TC3_TRACE_SPU") && std::getenv("VPN3_HIDDEN_PROBE")){
                std::fprintf(stderr,"[keyon] %d:%u %05x %04x %d %d\n",int(&core==&m_cores[1]),i,voice.startAddress,voice.pitch,int(voice.volumeLeft),int(voice.volumeRight));
            }
            if(blocked && std::getenv("VPN3_HIDDEN_PROBE") && std::getenv("TC3_TRACE_SPU"))
                std::fprintf(stderr,"[dialog] silent 1:%u %05x\n",i,voice.startAddress);
            voice.phase = Phase::Attack;""")
    # Both TC3 inputs are planar stereo. Consume all 256 frames from each
    # transfer before asking for the next one. Route core 0 through the
    # regular external input on core 1 using the guest's MMIX/volume settings.
    a=s.index("            // TC4 ADMA0 carries")
    b=s.index("            int32_t external",a)
    s=s[:a]+"""            if (m_admaFrame == 0u) {
                pullAdmaBlock(0u);
                pullAdmaBlock(1u);
            }

"""+s[b:]
    a=s.index("            const auto &pairs = m_cores[0].inputLeft;")
    b=s.index("            out.push_back",a)
    s=s[:a]+s[b:]
    for line in ("    static thread_local tc4::GuideSpeaker closeSpeaker;",
                 "        closeSpeaker = {};",
                 "        const int voice = tc4::voicePercent.load(std::memory_order_relaxed);",
                 "        const bool focus = tc4::guideFocus.load(std::memory_order_relaxed);"):
        s=replace(s,line+"\n","")
    from pathlib import Path
    s=replace(s,"namespace ps2x::iop::detail",Path(__file__).with_name("mixer.inl").read_text()+"\nnamespace ps2x::iop::detail")
    s=replace(s,"        const int effectsVolume = effectsVolumeSetting().load(std::memory_order_relaxed);", """        const tc3mix::Levels levels{{music,tc4::voicePercent.load(std::memory_order_relaxed),effectsVolumeSetting().load(std::memory_order_relaxed)}};
        static const bool traceBuses=std::getenv("VPN3_HIDDEN_PROBE") && std::getenv("TC3_QA_MIX");
        static thread_local tc3mix::Meter meter;""")
    s=replace(s,"                int32_t dryL = 0;", """                tc3mix::Stereo bus[3]{};
                int32_t dryL = 0;""")
    a=s.index("                    if ((vmixL & (1u << i))")
    b=s.index("                const uint32_t volumes =",a)
    s=s[:a]+"""                    // Advance samples, envelope, ENDX and IRQs even for a silent key-on.
                    if(tc3mix::dialogue.silent(coreIndex,i))continue;
                    auto& pair=bus[tc3mix::route(coreIndex,i)];
                    if (vmixL & (1u << i))pair.l+=(value * voice.volumeLeft) >> 15;
                    if (vmixR & (1u << i))pair.r+=(value * voice.volumeRight) >> 15;
                }
                for(unsigned i=0;i<3;++i){
                    const auto v=levels.apply(i,bus[i]);
                    dryL+=v.l;dryR+=v.r;
                    if(traceBuses)meter.observe(i,bus[i],v);
                }
"""+s[b:]
    s=replace(s,"                int32_t left = 0;", """                if(traceBuses)meter.finish(coreIndex,inputL,inputR,levels);
                int32_t left = 0;""")
    for chan in "LR":
        s=replace(s,"clamp16(dry"+chan+") * effectsVolume / 100","clamp16(dry"+chan+")")
        s=replace(s,"input"+chan+" * music / 100","input"+chan)
    for mask in ("0080","0040"):
        s=replace(s,"if (coreIndex && (mmix & 0x"+mask+"u))","if (mmix & 0x"+mask+"u)")
    return s

def film_clock(s):
    from pathlib import Path
    code=Path(__file__).with_name('film.inl').read_text()
    s=replace(s,'namespace ps2x::iop::detail',code+'\nnamespace ps2x::iop::detail')
    s=replace(s,'const uint32_t spuCyclesPerSample = super256','unsigned tc3FilmLeft = 0;\n        uint32_t spuCyclesPerSample = super256')
    return replace(s,'                schedulePendingDma();\n                servicePendingDmaInterrupts();\n                if (spu2Output.size()',"""                if (const unsigned period = tc3FilmRate.exchange(0,std::memory_order_relaxed)) {
                    spuCyclesPerSample=period;
                    tc3FilmLeft=8192;
                } else if (tc3FilmLeft) {
                    if (frames>=tc3FilmLeft) {
                        tc3FilmLeft=0;
                        spuCyclesPerSample=IopSpu2::kCyclesPerSample;
                    } else tc3FilmLeft-=frames;
                }
                schedulePendingDma();
                servicePendingDmaInterrupts();
                if (spu2Output.size()""")
