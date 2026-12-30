import struct
CARD_IMAGE_SIZE = 8_650_752


def u32(data, offset):
    return struct.unpack_from("<I", data, offset)[0]


def read_card(card, include_sidecars=False):
    if not card.startswith(b"Sony PS2 Memory Card Format ") or len(card) not in (8388608, CARD_IMAGE_SIZE):
        raise ValueError("Expected an 8 MB PS2 card image with or without ECC bytes")
    page_size, pages_per_cluster = struct.unpack_from("<HH", card, 0x28)
    if (page_size, pages_per_cluster, u32(card, 0x30)) != (512, 2, 8192):
        raise ValueError("Unexpected card geometry")
    stride = 512 if len(card)==8388608 else 528
    cluster_size = page_size * pages_per_cluster
    slots = cluster_size // 4
    allocation, allocation_end, root = struct.unpack_from("<III", card, 0x34)

    def cluster(index):
        if not 0 <= index < 8192:
            raise ValueError("Invalid card cluster")
        start = index * pages_per_cluster * stride
        return card[start:start + page_size] + card[start + stride:start + stride + page_size]

    def read_chain(index, length):
        output = bytearray()
        visited = set()
        while len(output) < length:
            if not 0 <= index < allocation_end or index in visited:
                raise ValueError("Invalid or truncated card chain")
            visited.add(index)
            output += cluster(allocation + index)
            table, entry = divmod(index, slots)
            indirect, fat_slot = divmod(table, slots)
            fat = u32(cluster(u32(card, 0x50 + 4 * indirect)), 4 * fat_slot)
            following = u32(cluster(fat), 4 * entry)
            if following == 0xffffffff or not following & 0x80000000:
                break
            index = following & 0x7fffffff
        if len(output) < length:
            raise ValueError("Truncated card file")
        return bytes(output[:length])

    entries = read_chain(root, u32(cluster(allocation + root), 4) * page_size)
    files = {}
    for offset in range(0, len(entries), page_size):
        flags = struct.unpack_from("<H", entries, offset)[0]
        name = entries[offset + 64:offset + 96].split(b"\0", 1)[0]
        if (flags & 0x8010) != 0x8010 or (name != b"TC3LOAD" and not include_sidecars):
            continue
        if not name or not all(c in b"ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789._-" for c in name):
            raise ValueError("Unexpected card filename")
        if name in (b".", b".."):
            continue
        files[name.decode("ascii")] = read_chain(u32(entries, offset + 0x10), u32(entries, offset + 4))
    if "TC3LOAD" not in files:
        raise ValueError("TC3LOAD was not found on the card")
    return files


