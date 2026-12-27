#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
程序化生成全部占位音效（16-bit / 22.05kHz / 单声道 WAV），输出到 Assets/Audio/。

为什么程序化生成：项目没有音频素材包，这里用「振荡器 + 噪声 + 包络」合成复古 8-bit 风格提示音，
只依赖 Python 标准库（math / random / struct / wave）；调整参数后重新运行本脚本即可替换整套音色。
如需正式音效，直接用同名 WAV 覆盖 Assets/Audio/ 下的文件即可，AudioLibrary 引用不会断。

用法：python scripts/generate_sfx.py
"""

import math
import os
import random
import struct
import wave

SR = 22050
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT_DIR = os.path.join(ROOT, "Assets", "Audio")


# ----------------------------------------------------------------------
# 基础合成工具
# ----------------------------------------------------------------------

def make_buffer(duration):
    return [0.0] * max(1, int(round(SR * duration)))


def _osc_sample(kind, phase, duty):
    if kind == "sine":
        return math.sin(phase)
    if kind == "square":
        return 1.0 if math.sin(phase) >= 0.0 else -1.0
    if kind == "pulse":
        frac = (phase / (2.0 * math.pi)) % 1.0
        return 1.0 if frac < duty else -1.0
    if kind == "saw":
        return 2.0 * ((phase / (2.0 * math.pi)) % 1.0) - 1.0
    if kind == "tri":
        frac = (phase / (2.0 * math.pi)) % 1.0
        return 4.0 * abs(frac - 0.5) - 1.0
    raise ValueError("unknown oscillator: " + kind)


def add_osc(buf, start, dur, f0, f1=None, kind="pulse", vol=0.5,
            attack=0.003, decay=0.08, duty=0.5, sustain=0.0):
    """叠加一段振荡器：f0→f1 指数滑音（None 表示不滑音），attack 线性起音，decay 指数衰减到 sustain。"""
    f1 = f0 if f1 is None else f1
    n = max(1, int(round(SR * dur)))
    i0 = int(round(SR * start))
    phase = 0.0
    fade = max(1, int(0.006 * SR))
    for i in range(n):
        t = i / SR
        u = i / max(1, n - 1)
        if f0 > 0.0 and f1 > 0.0 and f1 != f0:
            f = f0 * ((f1 / f0) ** u)
        else:
            f = f0
        phase += 2.0 * math.pi * f / SR
        s = _osc_sample(kind, phase, duty)
        env = 1.0
        if attack > 0.0:
            env *= min(1.0, t / attack)
        if decay > 0.0:
            env *= sustain + (1.0 - sustain) * math.exp(-t / decay)
        if n - i < fade:
            env *= (n - i) / fade
        idx = i0 + i
        if 0 <= idx < len(buf):
            buf[idx] += s * env * vol


def add_noise(buf, start, dur, vol=0.4, attack=0.001, decay=0.05, smooth=1.0, seed=1):
    """叠加一段噪声（smooth 越小越暗，用于枪声低频轰鸣 / 受击质感）。"""
    rng = random.Random(seed)
    n = max(1, int(round(SR * dur)))
    i0 = int(round(SR * start))
    y = 0.0
    fade = max(1, int(0.005 * SR))
    for i in range(n):
        t = i / SR
        x = rng.uniform(-1.0, 1.0)
        y += (x - y) * smooth
        env = 1.0
        if attack > 0.0:
            env *= min(1.0, t / attack)
        if decay > 0.0:
            env *= math.exp(-t / decay)
        if n - i < fade:
            env *= (n - i) / fade
        idx = i0 + i
        if 0 <= idx < len(buf):
            buf[idx] += y * env * vol


def finish(buf, peak=0.85):
    """归一化峰值并做首尾 3ms 淡入淡出，避免爆音与咔哒声。"""
    m = max((abs(v) for v in buf), default=0.0)
    if m > 1e-9:
        k = peak / m
        buf = [v * k for v in buf]
    edge = min(len(buf) // 2, int(0.003 * SR))
    for i in range(edge):
        g = i / float(edge)
        buf[i] *= g
        buf[-1 - i] *= g
    return buf


def write_wav(name, buf):
    os.makedirs(OUT_DIR, exist_ok=True)
    path = os.path.join(OUT_DIR, name)
    frames = b"".join(struct.pack("<h", int(max(-32767.0, min(32767.0, v * 32767.0)))) for v in buf)
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(frames)
    return path, len(buf) / float(SR)


# ----------------------------------------------------------------------
# 各音效
# ----------------------------------------------------------------------

def sfx_ui_click():
    b = make_buffer(0.06)
    add_osc(b, 0.0, 0.055, 1250, 900, "pulse", 0.35, decay=0.022, duty=0.4)
    add_noise(b, 0.0, 0.02, 0.08, decay=0.008, seed=2)
    return b


def sfx_pistol():
    b = make_buffer(0.2)
    add_noise(b, 0.0, 0.13, 0.55, decay=0.028, seed=11)
    add_osc(b, 0.0, 0.17, 300, 90, "pulse", 0.5, decay=0.05, duty=0.35)
    add_osc(b, 0.0, 0.2, 150, 55, "sine", 0.5, decay=0.075)
    return b


def sfx_rifle():
    b = make_buffer(0.13)
    add_noise(b, 0.0, 0.1, 0.5, decay=0.02, seed=12)
    add_osc(b, 0.0, 0.11, 520, 180, "pulse", 0.45, decay=0.032, duty=0.3)
    add_osc(b, 0.0, 0.13, 240, 100, "sine", 0.3, decay=0.045)
    return b


def sfx_shotgun():
    b = make_buffer(0.36)
    add_noise(b, 0.0, 0.3, 0.6, decay=0.075, smooth=0.35, seed=13)
    add_osc(b, 0.0, 0.34, 140, 45, "sine", 0.7, decay=0.13)
    add_osc(b, 0.0, 0.2, 100, 40, "pulse", 0.35, decay=0.08, duty=0.4)
    return b


def sfx_reload():
    b = make_buffer(0.4)
    add_osc(b, 0.0, 0.05, 1500, 900, "pulse", 0.28, decay=0.015, duty=0.3)
    add_noise(b, 0.0, 0.03, 0.15, decay=0.01, seed=21)
    add_osc(b, 0.06, 0.05, 900, 600, "pulse", 0.22, decay=0.02, duty=0.3)
    add_noise(b, 0.2, 0.06, 0.3, decay=0.025, smooth=0.6, seed=22)
    add_osc(b, 0.2, 0.08, 430, 260, "pulse", 0.35, decay=0.04, duty=0.4)
    add_osc(b, 0.28, 0.05, 1350, 1000, "pulse", 0.25, decay=0.015, duty=0.3)
    return b


def sfx_dryfire():
    b = make_buffer(0.08)
    add_osc(b, 0.0, 0.05, 1000, 520, "pulse", 0.35, decay=0.016, duty=0.35)
    add_noise(b, 0.0, 0.03, 0.12, decay=0.01, seed=23)
    return b


def sfx_hit_enemy():
    b = make_buffer(0.09)
    add_noise(b, 0.0, 0.05, 0.35, decay=0.016, seed=31)
    add_osc(b, 0.0, 0.08, 230, 110, "pulse", 0.4, decay=0.03, duty=0.4)
    return b


def sfx_enemy_die():
    b = make_buffer(0.34)
    add_osc(b, 0.0, 0.32, 380, 75, "pulse", 0.45, decay=0.14, duty=0.35)
    add_noise(b, 0.0, 0.2, 0.35, decay=0.05, smooth=0.6, seed=32)
    add_osc(b, 0.05, 0.28, 130, 55, "sine", 0.4, decay=0.11)
    return b


def sfx_player_hurt():
    b = make_buffer(0.28)
    add_osc(b, 0.0, 0.26, 190, 70, "saw", 0.5, decay=0.1)
    add_noise(b, 0.0, 0.12, 0.28, decay=0.04, smooth=0.4, seed=41)
    add_osc(b, 0.0, 0.26, 95, 50, "sine", 0.45, decay=0.12)
    return b


def sfx_player_die():
    b = make_buffer(0.85)
    for start, dur, f0, f1 in [(0.0, 0.16, 392, 370), (0.16, 0.16, 330, 311),
                               (0.33, 0.18, 262, 247), (0.52, 0.32, 196, 92)]:
        add_osc(b, start, dur, f0, f1, "pulse", 0.42, decay=0.22, duty=0.4)
        add_osc(b, start, dur, f0 * 0.5, f1 * 0.5, "tri", 0.25, decay=0.25)
    add_osc(b, 0.0, 0.85, 98, 45, "saw", 0.22, decay=0.5)
    return b


def sfx_coin():
    b = make_buffer(0.26)
    add_osc(b, 0.0, 0.07, 988, None, "pulse", 0.4, decay=0.07, duty=0.5)
    add_osc(b, 0.07, 0.19, 1319, None, "pulse", 0.42, decay=0.09, duty=0.5)
    add_osc(b, 0.07, 0.2, 2637, None, "sine", 0.15, decay=0.06)
    return b


def sfx_experience():
    b = make_buffer(0.16)
    add_osc(b, 0.0, 0.14, 880, 1320, "sine", 0.4, decay=0.05)
    add_osc(b, 0.02, 0.12, 1760, 2640, "sine", 0.12, decay=0.03)
    return b


def sfx_ammo_pickup():
    b = make_buffer(0.22)
    add_osc(b, 0.0, 0.05, 520, 320, "pulse", 0.3, decay=0.025, duty=0.35)
    add_noise(b, 0.04, 0.04, 0.22, decay=0.015, seed=51)
    add_osc(b, 0.04, 0.05, 700, 480, "pulse", 0.28, decay=0.03, duty=0.35)
    add_osc(b, 0.1, 0.09, 1050, 900, "pulse", 0.22, decay=0.045, duty=0.3)
    return b


def sfx_levelup():
    b = make_buffer(0.72)
    for i, f in enumerate([523, 659, 784, 1047]):
        add_osc(b, i * 0.085, 0.22, f, None, "pulse", 0.36, decay=0.16, duty=0.4)
        add_osc(b, i * 0.085, 0.22, f, None, "sine", 0.18, decay=0.18)
    for f in [523, 659, 784, 1047]:
        add_osc(b, 0.34, 0.36, f, None, "sine", 0.12, decay=0.25)
    return b


def sfx_purchase():
    b = make_buffer(0.34)
    add_osc(b, 0.0, 0.1, 740, None, "pulse", 0.38, decay=0.07, duty=0.45)
    add_osc(b, 0.08, 0.2, 1110, None, "pulse", 0.38, decay=0.11, duty=0.45)
    add_osc(b, 0.14, 0.16, 1480, None, "sine", 0.2, decay=0.09)
    add_noise(b, 0.0, 0.05, 0.1, decay=0.02, seed=61)
    return b


def sfx_purchase_fail():
    b = make_buffer(0.32)
    add_osc(b, 0.0, 0.13, 185, 170, "pulse", 0.38, decay=0.09, duty=0.4)
    add_osc(b, 0.15, 0.15, 155, 140, "pulse", 0.38, decay=0.1, duty=0.4)
    return b


def sfx_wave_start():
    b = make_buffer(0.8)
    for start, notes in [(0.0, [196.0, 246.94, 293.66]), (0.34, [246.94, 293.66, 392.0])]:
        for f in notes:
            add_osc(b, start, 0.4, f, None, "saw", 0.2, attack=0.035, decay=0.45, sustain=0.35)
    add_osc(b, 0.0, 0.3, 98, None, "pulse", 0.2, attack=0.02, decay=0.2, sustain=0.3)
    add_osc(b, 0.34, 0.42, 130.8, None, "pulse", 0.18, attack=0.02, decay=0.22, sustain=0.3)
    return b


def sfx_wave_clear():
    b = make_buffer(0.6)
    for i, f in enumerate([523, 659, 784]):
        add_osc(b, i * 0.1, 0.2, f, None, "pulse", 0.35, decay=0.12, duty=0.4)
        add_osc(b, i * 0.1, 0.2, f, None, "sine", 0.18, decay=0.14)
    add_osc(b, 0.3, 0.26, 1047, None, "pulse", 0.28, decay=0.16, duty=0.4)
    for f in [784, 1047, 1319]:
        add_osc(b, 0.3, 0.28, f, None, "sine", 0.2, decay=0.2)
    return b


def sfx_treasure_drop():
    b = make_buffer(0.6)
    for i, f in enumerate([1047, 1319, 1568, 2093]):
        add_osc(b, i * 0.075, 0.22, f, None, "sine", 0.32, decay=0.11)
        add_osc(b, i * 0.075, 0.1, f * 2, None, "sine", 0.08, decay=0.04)
    add_noise(b, 0.0, 0.35, 0.08, decay=0.12, smooth=0.15, seed=71)
    return b


def sfx_treasure_open():
    b = make_buffer(0.85)
    for i, f in enumerate([523, 659, 784, 1047]):
        add_osc(b, i * 0.08, 0.24, f, None, "sine", 0.34, decay=0.16)
        add_osc(b, i * 0.08, 0.16, f, None, "pulse", 0.2, decay=0.1, duty=0.4)
    for f in [1047, 1319, 1568, 2093]:
        add_osc(b, 0.34, 0.46, f, None, "sine", 0.15, decay=0.3)
    add_noise(b, 0.34, 0.4, 0.06, decay=0.18, smooth=0.1, seed=72)
    return b


def sfx_dash():
    b = make_buffer(0.24)
    add_noise(b, 0.0, 0.22, 0.45, decay=0.06, smooth=0.25, seed=81)
    add_osc(b, 0.0, 0.2, 320, 980, "sine", 0.32, decay=0.09)
    add_osc(b, 0.0, 0.16, 640, 1400, "tri", 0.16, decay=0.06)
    return b


def sfx_melee_swing():
    b = make_buffer(0.17)
    add_noise(b, 0.0, 0.15, 0.5, decay=0.045, smooth=0.22, seed=82)
    add_osc(b, 0.0, 0.14, 540, 180, "saw", 0.22, decay=0.05)
    return b


def sfx_melee_hit():
    b = make_buffer(0.16)
    add_osc(b, 0.0, 0.14, 190, 70, "pulse", 0.5, decay=0.05, duty=0.35)
    add_noise(b, 0.0, 0.06, 0.4, decay=0.02, smooth=0.5, seed=83)
    add_osc(b, 0.0, 0.12, 90, 48, "sine", 0.4, decay=0.07)
    return b


def sfx_heal():
    b = make_buffer(0.5)
    for i, f in enumerate([523, 659, 784, 1047]):
        add_osc(b, i * 0.075, 0.26, f, None, "sine", 0.36, decay=0.16)
        add_osc(b, i * 0.075, 0.14, f, None, "pulse", 0.12, decay=0.08, duty=0.35)
    add_noise(b, 0.05, 0.35, 0.05, decay=0.16, smooth=0.08, seed=84)
    return b


def sfx_enemy_shoot():
    b = make_buffer(0.22)
    add_osc(b, 0.0, 0.2, 420, 130, "saw", 0.4, decay=0.07)
    add_noise(b, 0.0, 0.1, 0.3, decay=0.03, smooth=0.45, seed=85)
    add_osc(b, 0.0, 0.18, 140, 60, "sine", 0.35, decay=0.08)
    return b


def sfx_enemy_slam():
    b = make_buffer(0.55)
    add_osc(b, 0.0, 0.5, 110, 38, "sine", 0.75, decay=0.16)
    add_osc(b, 0.0, 0.3, 160, 50, "pulse", 0.4, decay=0.1, duty=0.4)
    add_noise(b, 0.0, 0.45, 0.55, decay=0.12, smooth=0.12, seed=86)
    add_osc(b, 0.02, 0.25, 70, 35, "saw", 0.3, decay=0.12)
    return b


def sfx_enemy_charge():
    b = make_buffer(0.32)
    add_osc(b, 0.0, 0.3, 130, 440, "saw", 0.4, decay=0.18)
    add_noise(b, 0.0, 0.28, 0.32, decay=0.12, smooth=0.3, seed=87)
    return b


def sfx_victory():
    b = make_buffer(1.15)
    melody = [(0.0, 523), (0.14, 659), (0.28, 784), (0.42, 1047), (0.62, 1319)]
    for start, f in melody:
        add_osc(b, start, 0.34, f, None, "pulse", 0.34, decay=0.14, duty=0.4)
        add_osc(b, start, 0.38, f, None, "sine", 0.24, decay=0.2)
        add_osc(b, start, 0.38, f * 0.5, None, "tri", 0.16, decay=0.22)
    for f in [523, 659, 784, 1047, 1319]:
        add_osc(b, 0.62, 0.52, f, None, "sine", 0.12, decay=0.34)
    return b


# 文件名 → 生成函数（与 SfxId 一一对应；文件顺序不重要）
SOUNDS = [
    ("sfx_pistol.wav", sfx_pistol),
    ("sfx_rifle.wav", sfx_rifle),
    ("sfx_shotgun.wav", sfx_shotgun),
    ("sfx_reload.wav", sfx_reload),
    ("sfx_dryfire.wav", sfx_dryfire),
    ("sfx_hit_enemy.wav", sfx_hit_enemy),
    ("sfx_enemy_die.wav", sfx_enemy_die),
    ("sfx_player_hurt.wav", sfx_player_hurt),
    ("sfx_player_die.wav", sfx_player_die),
    ("sfx_coin.wav", sfx_coin),
    ("sfx_experience.wav", sfx_experience),
    ("sfx_ammo_pickup.wav", sfx_ammo_pickup),
    ("sfx_levelup.wav", sfx_levelup),
    ("sfx_purchase.wav", sfx_purchase),
    ("sfx_purchase_fail.wav", sfx_purchase_fail),
    ("sfx_wave_start.wav", sfx_wave_start),
    ("sfx_wave_clear.wav", sfx_wave_clear),
    ("sfx_treasure_drop.wav", sfx_treasure_drop),
    ("sfx_treasure_open.wav", sfx_treasure_open),
    ("sfx_ui_click.wav", sfx_ui_click),
    ("sfx_dash.wav", sfx_dash),
    ("sfx_melee_swing.wav", sfx_melee_swing),
    ("sfx_melee_hit.wav", sfx_melee_hit),
    ("sfx_heal.wav", sfx_heal),
    ("sfx_enemy_shoot.wav", sfx_enemy_shoot),
    ("sfx_enemy_slam.wav", sfx_enemy_slam),
    ("sfx_enemy_charge.wav", sfx_enemy_charge),
    ("sfx_victory.wav", sfx_victory),
]


def main():
    total_bytes = 0
    for name, fn in SOUNDS:
        buf = finish(fn())
        path, seconds = write_wav(name, buf)
        size = os.path.getsize(path)
        total_bytes += size
        print("%-24s %5.2fs  %6d bytes" % (name, seconds, size))
    print("共 %d 个音效，合计 %.1f KB → %s" % (len(SOUNDS), total_bytes / 1024.0, os.path.normpath(OUT_DIR)))


if __name__ == "__main__":
    main()
