        // TC3 splits the alpha clear and depth-to-alpha tiles across consecutive
        // DIRECT transfers. Kzgs normally discards unfinished tags, since IMAGE
        // uploads have their own headers. Retain only the split PACKED A+D lists.
        struct SplitGif {
            alignas(16) uint8_t bytes[64 + 1632];
            uint32_t pending = 0;
        };
        static thread_local SplitGif split;
        if (split.pending) {
            const uint32_t prefix = split.pending;
            split.pending = 0;
            const bool clear = prefix == 48;
            // Last two writes are ZBUF_1/TEST_1 or TEXFLUSH/CLAMP_1.
            if (size == (clear ? 272u : 1632u) &&
                data[8] == (clear ? 0x4e : 0x3f) && data[24] == (clear ? 0x47 : 0x08) &&
                isCompleteGifSequence(data + 32, size - 32)) {
                std::memcpy(split.bytes + prefix, data, size);
                size += prefix;
                data = split.bytes;
            } else {
                // Unexpected next packet. Preserve ordering and the backend's
                // usual incomplete-tag behavior, then handle the new packet.
                flushPacketBatch();
                kzgsGifTransfer(3, split.bytes, prefix / 16);
            }
        }
        if (size == 48 || size == 64) {
            uint64_t tag, regs;
            std::memcpy(&tag, data, 8);
            std::memcpy(&regs, data + 8, 8);
            const bool packedAD = (tag >> 58) == 4 && regs == 14 && (tag & 0xffff) == size / 16 + 1;
            if (packedAD && (size == 48
                ? data[24] == 0x4c && data[40] == 0x01
                : data[24] == 0x18 && data[40] == 0x4e && data[56] == 0x06)) {
                std::memcpy(split.bytes, data, size);
                split.pending = size;
                return;
            }
        }
