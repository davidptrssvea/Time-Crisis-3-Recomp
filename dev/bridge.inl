namespace {
    // When the producer is late there is no new PCM for SoundTouch to process.
    // Stretch a short portion of the remaining stereo audio at the consumer.
    // Only read committed frames. Never rewind into storage the producer owns.
    std::atomic<uint64_t> tc3Bridges{0}, tc3StretchedFrames{0};
    // Grow the safety margin only when device callbacks get well ahead of
    // the producer. Keep this on the producer thread, publishing only a size.
    std::atomic<size_t> tc3Margin{0};
    struct Tc3BufferControl {
        uint64_t previous = 0;
        size_t extra = 0;
        size_t observe(uint64_t device, size_t frames, size_t queued)
        {
            const uint64_t gap = device - previous;
            if (previous && gap >= 2400 && queued < 9600)
                extra = std::min<size_t>(6720, extra + std::min<uint64_t>(gap-960,4320));
            else
                extra -= std::min(extra, frames / 64);
            previous = device;
            tc3Margin.store(extra,std::memory_order_relaxed);
            return queued > extra ? queued - extra : 0;
        }
    };

    size_t tc3Stretch(int16_t *out, size_t frames, const int16_t *src, size_t queued)
    {
        // Search for a similar waveform at a later offset, shared by both channels.
        // Overlap those two windows once, maintaining the original sample rate.
        if (frames < 240 || frames > 1024 || queued < 3*frames/4) return 0;
        const size_t overlap = frames / 4;
        const size_t lo = queued < 4320 ? 3*frames / 5 : frames / 3;
        const size_t hi = std::min(frames - overlap, queued - overlap);
        size_t lag = 0;
        uint64_t best = UINT64_MAX;
        // At a silent scene boundary every shift is equally good. Prefer
        // the longer shift so the quiet tail covers a cold graphics upload.
        for (size_t d = hi; d >= lo; --d)
        {
            if (frames - d > queued) continue;
            uint64_t cost = 0;
            for (size_t i = 0; i < 2 * overlap; ++i)
            {
                const int diff = int(src[i]) - src[2*d+i];
                cost += uint64_t(int64_t(diff) * diff);
                if (cost >= best) break;
            }
            if (cost < best)
            {
                best = cost;
                lag = d;
                if (best == 0) break;
            }
        }
        if (!lag) return 0;
        const size_t consumed = frames - lag;
        std::memcpy(out, src, lag * 2 * sizeof(*out));
        for (size_t i = 0; i < overlap; ++i)
        {
            const int w = int(i);
            for (size_t ch = 0; ch < 2; ++ch)
            {
                const int a = src[2*(lag+i)+ch];
                const int b = src[2*i+ch];
                out[2*(lag+i)+ch] = int16_t(a + (b-a)*w / int(overlap-1));
            }
        }
        std::memcpy(out + 2*(lag+overlap), src + 2*overlap, 2*(consumed-overlap)*sizeof(*out));
        tc3Bridges.fetch_add(1, std::memory_order_relaxed);
        tc3StretchedFrames.fetch_add(lag, std::memory_order_relaxed);
        return consumed;
    }
    // Only the consumer touches this state. Keep part of the next waveform
    // for a stereo overlap if the producer stops publishing for >= 30 ms.
    // The logical cursor still advances, so an exhausted ring reports a
    // genuine underrun. Normal playback never adds latency for this case.
    std::atomic<uint64_t> tc3LongBlocks{0};
    struct Tc3LongGap {
        const void *owner = nullptr;
        size_t lastWrite = 0, block = 0, stale = 0, expected = 0;
        bool pending = false;
        int16_t tail[1024];

        size_t render(const int16_t *src, size_t capacity, size_t read, size_t write,
                      size_t queued, int16_t *out, size_t frames)
        {
            if (owner != src || block != frames || (pending && read != expected)) {
                pending = false;
                owner = src;
                block = frames;
                lastWrite = write;
                stale = 0;
            } else {
                stale = write == lastWrite ? stale + frames : 0;
                lastWrite = write;
            }
            const size_t overlap = frames / 2;
            const bool extend = stale >= 1440 && queued <= 6240 && queued >= frames + overlap;
            if (!extend && !pending) return 0;
            if (queued < frames) { pending = false; return 0; }

            int16_t window[2*2560];
            const size_t range = extend && pending ?
                std::min(frames*3/4, queued-frames-overlap) : 0;
            const size_t count = frames + (extend ? overlap : 0) + range;
            const size_t first = std::min(count, capacity-read);
            std::memcpy(window, src+2*read, 2*first*sizeof(int16_t));
            if (first < count)
                std::memcpy(window+2*first, src, 2*(count-first)*sizeof(int16_t));

            // Match both channels at one offset. When input resumes, fade
            // into the unshifted signal and release the temporary overlap.
            size_t shift = 0;
            uint64_t best = UINT64_MAX;
            if (range) for (size_t d=0; d<=range; ++d) {
                uint64_t cost = 0;
                for (size_t i=0; i<overlap; i+=4) {
                    const int l = int(tail[2*i])-window[2*(d+i)];
                    const int r = int(tail[2*i+1])-window[2*(d+i)+1];
                    cost += uint64_t(int64_t(l)*l + int64_t(r)*r);
                    if (cost >= best) break;
                }
                if (cost < best) { best = cost; shift = d; }
                if (!best) break;
            }
            std::memcpy(out, window+2*shift, 2*frames*sizeof(int16_t));
            if (pending) for (size_t i=0; i<2*overlap; ++i)
                out[i] = int16_t(tail[i] + (int(out[i])-tail[i])*int(i/2)/int(overlap-1));
            pending = extend;
            if (!extend) return frames;
            std::memcpy(tail, window+2*(shift+frames), 2*overlap*sizeof(int16_t));
            const size_t used = frames / 6;
            expected = (read+used) % capacity;
            tc3LongBlocks.fetch_add(1, std::memory_order_relaxed);
            tc3Bridges.fetch_add(1, std::memory_order_relaxed);
            tc3StretchedFrames.fetch_add(frames-used, std::memory_order_relaxed);
            return used;
        }
    };
    thread_local Tc3LongGap tc3Gap;
}
