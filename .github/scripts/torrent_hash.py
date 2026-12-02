"""O info hash (v1, SHA-1) de um arquivo .torrent: uma linha, em minúsculas. Uso: python3 -I torrent_hash.py <arquivo>"""
import hashlib
import sys


def _decode(b, i):
    c = b[i:i + 1]
    if c == b"i":
        j = b.index(b"e", i)
        return None, j + 1
    if c in (b"l", b"d"):
        i += 1
        while b[i:i + 1] != b"e":
            _, i = _decode(b, i)
        return None, i + 1
    j = b.index(b":", i)
    return b[j + 1:j + 1 + int(b[i:j])], j + 1 + int(b[i:j])


def info_hash(data):
    if data[:1] != b"d":
        raise ValueError("não é um .torrent")
    i = 1
    while data[i:i + 1] != b"e":
        key, i = _decode(data, i)
        start = i
        _, i = _decode(data, i)
        if key == b"info":
            return hashlib.sha1(data[start:i]).hexdigest()
    raise ValueError("sem info")


if __name__ == "__main__":
    print(info_hash(open(sys.argv[1], "rb").read()))
