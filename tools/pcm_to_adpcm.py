"""Squeeze a sound (24 kHz mono 16-bit .pcm) to a quarter of its size: IMA ADPCM, 4 bits a sample.

    python tools/pcm_to_adpcm.py assets/theresia_music.pcm     -> assets/theresia_music.adpcm (and removes the .pcm)

.adpcm: int sample count, then two samples to a byte (low nibble first), starting from silence. Assets.LoadSound
decodes it back. No libraries needed on either side.
"""
import os, struct, sys
import numpy as np

STEPS = [7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 21, 23, 25, 28, 31, 34, 37, 41, 45, 50, 55, 60, 66, 73, 80, 88, 97,
         107, 118, 130, 143, 157, 173, 190, 209, 230, 253, 279, 307, 337, 371, 408, 449, 494, 544, 598, 658, 724, 796,
         876, 963, 1060, 1166, 1282, 1411, 1552, 1707, 1878, 2066, 2272, 2499, 2749, 3024, 3327, 3660, 4026, 4428,
         4871, 5358, 5894, 6484, 7132, 7845, 8630, 9493, 10442, 11487, 12635, 13899, 15289, 16818, 18500, 20350,
         22385, 24623, 27086, 29794, 32767]
INDEX = [-1, -1, -1, -1, 2, 4, 6, 8]

for path in sys.argv[1:]:
    pcm = np.fromfile(path, dtype="<i2").astype(int)
    pred, idx, codes = 0, 0, []
    for s in pcm:
        step = STEPS[idx]
        diff = int(s) - pred
        code = 8 if diff < 0 else 0
        diff = abs(diff)
        delta = step >> 3
        if diff >= step: code |= 4; diff -= step; delta += step
        step >>= 1
        if diff >= step: code |= 2; diff -= step; delta += step
        step >>= 1
        if diff >= step: code |= 1; delta += step
        pred = max(-32768, min(32767, pred - delta if code & 8 else pred + delta))
        idx = max(0, min(88, idx + INDEX[code & 7]))
        codes.append(code)
    if len(codes) % 2: codes.append(0)
    c = np.array(codes, dtype=np.uint8)
    out = os.path.splitext(path)[0] + ".adpcm"
    with open(out, "wb") as f:
        f.write(struct.pack("<i", len(pcm)))
        f.write((c[0::2] | (c[1::2] << 4)).astype(np.uint8).tobytes())
    os.remove(path)
    print(out, os.path.getsize(out))
