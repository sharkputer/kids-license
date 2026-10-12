# -*- coding: utf-8 -*-
"""m05_photo.gif(카운트 5부터)에서 카운트 3부터 세는 버전을 잘라 만든다.

원본은 프레임마다 지역 팔레트를 쓰고 disposal=1(이전 화면 위에 덮어그리기)로 "달라진
부분만" 그리는 GIF다. 그래서 앞 프레임을 그냥 지울 수 없다 — 숫자 3이 나오기 직전
프레임은 99%가 투명해서 그 앞 프레임들이 그려 둔 화면이 비쳐 보인다.

그래서 이렇게 만든다:
  새 프레임 0~k-1 = 잘라 낸 시점의 화면 한 장. 누적 합성 결과라 색이 566가지여서 256색
                    팔레트 한 장에 안 들어가므로, 많이 쓰이는 색부터 255색씩 여러 장으로
                    나눠 쌓는다(나머지는 투명으로 둬서 앞 장이 비쳐 보이게).
  새 프레임 k~    = 원본 프레임 블록을 바이트 그대로 복사. 팔레트도 LZW 데이터도 손대지
                    않으니 색이 원본과 완전히 같다.

전체 프레임 수를 150(= 4.50초)으로 맞추려고 자르는 지점을 k에 따라 정한다.
"""
import io
import os
import struct
import os
import sys

import numpy as np
from PIL import Image

ASSETS = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'src', 'kids_license', 'kids_license', 'Assets')
SRC = os.path.join(ASSETS, 'm05_photo.gif')
# 인자를 안 주면 원본과 같은 Assets 폴더를 본다 — 저장소 어디서 돌려도 같게 동작한다
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ASSETS, 'm05_photo_count3.gif')

TOTAL_FRAMES = 150   # 프레임당 30ms이므로 4.50초
LAST = 240           # 원본 마지막 프레임
DELAY = 3            # 100분의 1초 단위 = 30ms
MAX_COLORS = 255     # 인덱스 0은 투명 자리로 비워 둔다


def skip_sub(d, p):
    while True:
        n = d[p]
        p += 1
        if n == 0:
            return p
        p += n


def parse(data):
    """GIF를 (헤더, NETSCAPE 블록, [(GCE, 이미지블록)...])로 쪼갠다."""
    w, h, flags = struct.unpack('<HHB', data[6:11])
    if flags & 0x80:
        raise SystemExit('전역 팔레트가 있는 GIF는 이 스크립트가 다루지 않는다')
    header = data[:13]
    netscape = b''
    gce = b''
    blocks = []
    pos = 13
    while pos < len(data):
        b = data[pos]
        if b == 0x21:
            label = data[pos + 1]
            if label == 0xF9:
                p = skip_sub(data, pos + 2)
                gce = data[pos:p]
            elif label == 0xFF:
                size = data[pos + 2]
                p = skip_sub(data, pos + 3 + size)
                netscape = data[pos:p]
            else:
                p = skip_sub(data, pos + 2)
            pos = p
        elif b == 0x2C:
            p = pos + 10
            lflags = data[pos + 9]
            if lflags & 0x80:
                p += 3 * (2 ** ((lflags & 0x07) + 1))
            p += 1
            p = skip_sub(data, p)
            blocks.append((gce, data[pos:p]))
            pos = p
        elif b == 0x3B:
            break
        else:
            raise SystemExit('알 수 없는 블록 0x%02x' % b)
    return header, netscape, blocks, w, h


def color_keys(rgb_flat):
    return (rgb_flat[:, 0].astype(np.uint32) << 16) | (rgb_flat[:, 1].astype(np.uint32) << 8) | rgb_flat[:, 2]


def screen_at(path, frame_index):
    im = Image.open(path)
    im.seek(frame_index)
    return np.asarray(im.convert('RGB'))


def split_colors(screen):
    """화면 한 장을 255색씩 담는 층으로 나눈다. 반환: [(인덱스 2차원 배열, 색 목록)...]"""
    h, w = screen.shape[:2]
    flat = screen.reshape(-1, 3)
    keys = color_keys(flat)
    vals, cnts = np.unique(keys, return_counts=True)
    order = np.argsort(-cnts)
    vals = vals[order]

    layers = []
    for start in range(0, len(vals), MAX_COLORS):
        group = vals[start:start + MAX_COLORS]
        lut = np.zeros(1 << 24, dtype=np.uint8)
        for i, v in enumerate(group):
            lut[v] = i + 1
        idx = lut[keys].reshape(h, w)
        colors = [((int(v) >> 16) & 0xFF, (int(v) >> 8) & 0xFF, int(v) & 0xFF) for v in group]
        layers.append((idx, colors))
    return layers


def build_p_image(indices2d, colors):
    img = Image.fromarray(indices2d, mode='P')
    pal = [0, 0, 0]
    for c in colors:
        pal += [c[0], c[1], c[2]]
    pal += [0, 0, 0] * (256 - len(colors) - 1)
    img.putpalette(pal)
    return img


def encode_image_block(pil_p_image, left, top):
    """P 모드 이미지 한 장을 GIF Image Descriptor + 지역 팔레트 + LZW 데이터로 만든다."""
    buf = io.BytesIO()
    # interlace=False가 중요하다 — PIL은 기본으로 인터레이스(줄 건너뛰기) 순서로 저장하는데,
    # 아래에서 디스크립터를 다시 만들 때 그 비트를 빠뜨리면 디코더가 줄 순서를 잘못 읽어
    # 첫 줄만 맞고 나머지가 뒤섞인다(이 스크립트를 짜면서 실제로 겪음).
    pil_p_image.save(buf, format='GIF', optimize=False, transparency=0, interlace=False)
    raw = buf.getvalue()

    gflags = raw[10]
    p = 13
    gct = None
    if gflags & 0x80:
        n = 3 * (2 ** ((gflags & 0x07) + 1))
        gct = raw[13:13 + n]
        p = 13 + n
    while raw[p] != 0x2C:
        if raw[p] == 0x21:
            label = raw[p + 1]
            if label == 0xFF:
                size = raw[p + 2]
                p = skip_sub(raw, p + 3 + size)
            else:
                p = skip_sub(raw, p + 2)
        else:
            raise SystemExit('예상 못한 블록 0x%02x' % raw[p])

    start = p
    lflags = raw[p + 9]
    q = p + 10
    lct = None
    if lflags & 0x80:
        n = 3 * (2 ** ((lflags & 0x07) + 1))
        lct = raw[q:q + n]
        q += n
    q += 1
    q = skip_sub(raw, q)
    body = raw[start:q]

    # PIL은 보통 전역 팔레트로 저장한다 — 지역 팔레트로 옮겨 넣어야 다른 프레임과 섞이지 않는다.
    if lct is None:
        if gct is None:
            raise SystemExit('팔레트를 찾지 못했다')
        ncol = len(gct) // 3
        bits = max(1, (ncol - 1).bit_length())
        desc = struct.pack('<HHHHB', left, top, pil_p_image.width, pil_p_image.height, 0x80 | (bits - 1))
        return b'\x2c' + desc + gct + body[10:]

    desc = struct.pack('<HHHHB', left, top, pil_p_image.width, pil_p_image.height, lflags)
    return b'\x2c' + desc + body[10:]


def gce_bytes(delay, transparent_index=0, disposal=1):
    packed = (disposal << 2) | 0x01
    return b'\x21\xf9\x04' + bytes([packed]) + struct.pack('<H', delay) + bytes([transparent_index]) + b'\x00'


def crop_layer(idx, colors):
    """투명이 아닌 부분만 잘라 (이미지, left, top)으로 만든다 — 파일 크기를 줄인다."""
    ys, xs = np.nonzero(idx)
    if len(ys) == 0:
        raise SystemExit('빈 층이 생겼다')
    y0, y1, x0, x1 = int(ys.min()), int(ys.max()), int(xs.min()), int(xs.max())
    return build_p_image(idx[y0:y1 + 1, x0:x1 + 1], colors), x0, y0


def main():
    data = open(SRC, 'rb').read()
    header, netscape, blocks, w, h = parse(data)
    print('원본 프레임 %d개, %d바이트' % (len(blocks), len(data)))

    # 첫 화면을 몇 장으로 쌓을지가 자르는 지점을 바꾸고, 자르는 지점이 다시 색 수를 바꾼다 —
    # 몇 번 돌려 수렴시킨다.
    k = 3
    for _ in range(6):
        cut = LAST - (TOTAL_FRAMES - k)      # 남기는 원본 프레임은 cut+1 .. LAST
        screen = screen_at(SRC, cut)
        layers = split_colors(screen)
        if len(layers) == k:
            break
        k = len(layers)
    else:
        raise SystemExit('프레임 수가 수렴하지 않았다')

    print('자르는 지점: 원본 프레임 %d 시점 화면을 %d장으로 쌓고, 원본 %d~%d을 그대로 복사'
          % (cut, k, cut + 1, LAST))
    total_colors = sum(len(c) for _, c in layers)
    print('그 시점 화면의 색 %d가지 → 층별 %s색' % (total_colors, '+'.join(str(len(c)) for _, c in layers)))

    out = bytearray()
    out += header
    out += netscape
    # 많이 쓰이는 색이 담긴 층이 맨 아래에 와야(= 먼저 그려야) 나머지 층이 그 위를 메꾼다.
    for idx, colors in layers:
        img, left, top = crop_layer(idx, colors)
        out += gce_bytes(DELAY) + encode_image_block(img, left, top)
    for g, img_block in blocks[cut + 1:LAST + 1]:
        out += g + img_block
    out += b'\x3b'

    open(OUT, 'wb').write(bytes(out))
    nframes = k + (LAST - cut)
    shutter_index = k + (206 - (cut + 1))
    print('새 파일 %s' % OUT)
    print('  프레임 %d개, %.2f초, %d바이트 (원본의 %.0f%%)'
          % (nframes, nframes * DELAY / 100, len(out), 100 * len(out) / len(data)))
    print('  원본 셔터 프레임 206 → 새 프레임 %d = %.2f초' % (shutter_index, shutter_index * DELAY / 100))


if __name__ == '__main__':
    main()
