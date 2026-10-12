# -*- coding: utf-8 -*-
"""잘라 만든 GIF가 원본과 같은 색으로 나오는지 픽셀로 대조한다.

새 프레임 k-1(첫 화면을 다 쌓은 시점)이 원본 프레임 cut과 같아야 하고,
그 뒤 프레임들은 원본 cut+1.. 과 한 장씩 같아야 한다.
"""
import os
import sys

import numpy as np
from PIL import Image

ASSETS = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'src', 'kids_license', 'kids_license', 'Assets')
SRC = os.path.join(ASSETS, 'm05_photo.gif')
# 인자를 안 주면 원본과 같은 Assets 폴더를 본다 — 저장소 어디서 돌려도 같게 동작한다
NEW = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ASSETS, 'm05_photo_count3.gif')
LAYERS = 3   # 첫 화면을 쌓는 데 쓴 프레임 수
CUT = 93     # 그 시점의 원본 프레임


def frames(path):
    im = Image.open(path)
    for i in range(im.n_frames):
        im.seek(i)
        yield i, np.asarray(im.convert('RGB'))


def main():
    orig = {i: a for i, a in frames(SRC)}
    new = {i: a for i, a in frames(NEW)}
    print('원본 %d프레임 / 새 파일 %d프레임' % (len(orig), len(new)))

    pairs = [(LAYERS - 1, CUT)]
    for j in range(LAYERS, len(new)):
        pairs.append((j, CUT + 1 + (j - LAYERS)))

    worst = 0
    bad = 0
    for new_i, orig_i in pairs:
        if orig_i not in orig:
            print('원본에 프레임 %d이 없다' % orig_i)
            bad += 1
            continue
        d = np.abs(new[new_i].astype(np.int16) - orig[orig_i].astype(np.int16))
        m = int(d.max())
        worst = max(worst, m)
        if m != 0:
            bad += 1
            diff_px = int((d.sum(axis=2) > 0).sum())
            print('  다름: 새 %d ↔ 원본 %d — 최대 채널 차이 %d, 다른 픽셀 %d개' % (new_i, orig_i, m, diff_px))

    print('대조한 쌍 %d개, 다른 쌍 %d개, 최대 채널 차이 %d' % (len(pairs), bad, worst))
    if bad == 0:
        print('→ 모든 프레임이 원본과 픽셀 단위로 완전히 같다(색 변화 없음)')

    # 첫 화면을 쌓는 중간 단계도 확인 — 몇 픽셀이 늦게 메꿔지는지
    for j in range(LAYERS):
        d = np.abs(new[j].astype(np.int16) - orig[CUT].astype(np.int16))
        n = int((d.sum(axis=2) > 0).sum())
        print('첫 화면 %d장까지 쌓은 상태: 아직 다른 픽셀 %d개 (%.5f%%)'
              % (j + 1, n, 100 * n / (d.shape[0] * d.shape[1])))


if __name__ == '__main__':
    main()
