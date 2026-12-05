#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
ShadowForge (code_4) 商业级竖屏 UI 资产与 9-Slice 皮肤管线
对标《无尽宝藏》(1_20mb.mp4) ×《英雄没有闪》商业上线标准，融合东方水墨武侠手绘厚描边质感：
- 手绘微抖动焦墨粗描边（零机械矢量僵硬感）
- 宣纸/羊皮纸纤维纹理 + 水彩冷暖晕染 + 纸边微缺口（撕边/刻痕质感）
- 雕刻青石砖分隔条、暖革技能带、古木暗纹底座、切角漫画主按钮（金/玉/朱/石）
- 12 个装备空槽清晰手绘墨线剪影（重剑/冠笠/武服/护肩/护臂/快靴/剑翼/腰带/玉佩/扳指/符箓/道印）
- 视觉化心法树青铜底图、大圆核心槽、六角小天赋槽、六角子页签
- 对 AI 生成的 bespoke 图标执行边缘泛洪去白底 + 去白边 + 统一留白裁剪
"""
import math
import os
from collections import deque
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[2]  # code_4
UI_OUT = ROOT / "Assets" / "Resources" / "Art" / "UI"
ICON_OUT = ROOT / "Assets" / "Resources" / "Art" / "Icons"

INK_DARK = (32, 23, 17, 255)
INK_DEEP = (22, 15, 11, 255)


def fbm_noise(h, w, seed=101, scales=(4, 10, 24, 56)):
    """生成无缝柔和的宣纸/木纹/石面多频噪波 [0, 1]。"""
    rng = np.random.default_rng(seed)
    acc = np.zeros((h, w), dtype=np.float32)
    amp_sum = 0.0
    amp = 1.0
    for sc in scales:
        gh = max(2, h // sc + 2)
        gw = max(2, w // sc + 2)
        grid = rng.random((gh, gw), dtype=np.float32)
        im = Image.fromarray((grid * 255).astype(np.uint8), mode="L").resize((w, h), Image.BICUBIC)
        acc += (np.asarray(im, dtype=np.float32) / 255.0) * amp
        amp_sum += amp
        amp *= 0.55
    acc /= max(1e-5, amp_sum)
    # 加一点极细的宣纸纤维颗粒
    fine = rng.normal(0.0, 0.035, (h, w)).astype(np.float32)
    return np.clip(acc + fine, 0.0, 1.0)


def hex_rgb(h):
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))


def organic_rect_sdf(w, h, pad, radius, wobble_amp=1.35, notch_list=None, seed=7):
    """带手绘墨笔微抖动与可选边缘缺口（撕边羊皮纸/漫画按钮）的有向距离场。"""
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    cx, cy = (w - 1) * 0.5, (h - 1) * 0.5
    hx = cx - pad
    hy = cy - pad
    r = float(radius)

    # 手绘边缘轻微起伏（沿周长平滑正弦叠加，不破坏 9-slice 中段拉伸）
    ang = np.arctan2(yy - cy, xx - cx)
    rng = np.random.default_rng(seed)
    p1, p2, p3 = rng.uniform(0, 6.28, 3)
    wobble = (
        np.sin(ang * 7.0 + p1) * 0.45
        + np.sin(ang * 15.0 + p2) * 0.35
        + np.sin(ang * 29.0 + p3) * 0.20
    ) * wobble_amp

    # 在中心拉伸区压低抖动，保证 9-slice 拉伸笔直自然
    mid_x = np.clip(1.0 - np.abs(xx - cx) / max(1.0, hx * 0.65), 0.0, 1.0)
    mid_y = np.clip(1.0 - np.abs(yy - cy) / max(1.0, hy * 0.65), 0.0, 1.0)
    wobble *= (1.0 - 0.55 * np.maximum(mid_x, mid_y))

    qx = np.abs(xx - cx) - (hx - r)
    qy = np.abs(yy - cy) - (hy - r)
    outside = np.sqrt(np.maximum(qx, 0.0) ** 2 + np.maximum(qy, 0.0) ** 2)
    inside = np.minimum(np.maximum(qx, qy), 0.0)
    sdf = outside + inside - r + wobble

    # 可选羊皮纸/漫画按钮三角小缺口（在边距外侧，位于角落区附近不影响 9-slice 中心拉伸）
    if notch_list:
        for (nx, ny, depth, width) in notch_list:
            # 距缺口点的菱形/三角切槽
            d_notch = np.sqrt(((xx - nx) / max(1.0, width)) ** 2 + ((yy - ny) / max(1.0, depth)) ** 2)
            carve = np.clip(1.0 - d_notch, 0.0, 1.0) * depth * 1.15
            sdf = np.maximum(sdf, sdf + carve)
    return sdf


def save_rgba(arr, path):
    path.parent.mkdir(parents=True, exist_ok=True)
    Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), mode="RGBA").save(path)


def make_parchment_panel(w=256, h=256, pad=10, radius=10, border_w=4.5,
                         base_hex="EFE5CE", edge_hex="CBB994", notches=True, seed=11):
    """1_20mb.mp4 核心羊皮纸卷轴弹窗底（带宣纸纤维、四角做旧微暗、撕边小缺口、焦墨粗外框）。"""
    notch_list = None
    if notches:
        notch_list = [
            (pad + 2, 44, 5.5, 4.5),
            (w - pad - 2, h - 44, 6.0, 4.5),
            (w - 46, pad + 2, 5.0, 5.5),
            (46, h - pad - 2, 5.5, 5.0),
        ]
    sdf = organic_rect_sdf(w, h, pad, radius, wobble_amp=1.1, notch_list=notch_list, seed=seed)
    noise = fbm_noise(h, w, seed=seed + 100, scales=(5, 14, 34))

    b_col = np.array(hex_rgb(base_hex), dtype=np.float32)
    e_col = np.array(hex_rgb(edge_hex), dtype=np.float32)
    ink = np.array(INK_DARK[:3], dtype=np.float32)

    # 内边距阴影（靠近边缘暖棕渐变做旧，像真宣纸/羊皮纸）
    edge_t = np.clip((-sdf - border_w) / 26.0, 0.0, 1.0)
    edge_t = edge_t ** 0.75

    # 顶部极细高光 + 底部微暖阴影
    yy = np.linspace(0.0, 1.0, h, dtype=np.float32)[:, None]
    grad = np.broadcast_to(yy, (h, w))

    rgb = e_col[None, None, :] * (1.0 - edge_t[:, :, None]) + b_col[None, None, :] * edge_t[:, :, None]
    # 宣纸纹理起伏 + 上亮下微沉
    grain = (noise - 0.5) * 20.0 + (0.5 - grad) * 10.0
    rgb = rgb + grain[:, :, None]

    # 内描边极细暖金高光（距墨线 2~6px 处微微提亮）
    inner_hi = np.clip(1.0 - np.abs((-sdf) - (border_w + 3.0)) / 3.5, 0.0, 1.0)
    rgb = rgb + inner_hi[:, :, None] * 14.0

    # 焦墨外描边
    ink_mask = np.clip((sdf + border_w) * 0.85, 0.0, 1.0)
    rgb = rgb * (1.0 - ink_mask[:, :, None]) + ink[None, None, :] * ink_mask[:, :, None]

    # 外部极轻微投影（只向下偏移 3px，增强浮层立体感）
    alpha = np.clip(0.8 - sdf, 0.0, 1.0)
    out = np.zeros((h, w, 4), dtype=np.float32)
    out[:, :, :3] = np.clip(rgb, 0, 255)
    out[:, :, 3] = alpha * 255.0

    # 加柔化底部外阴影
    sh_sdf = np.roll(sdf, 4, axis=0)
    sh_a = np.clip(1.0 - np.maximum(0.0, sh_sdf) / 7.5, 0.0, 1.0) * 0.34
    out_a = out[:, :, 3] / 255.0
    comb_a = out_a + sh_a * (1.0 - out_a)
    for c in range(3):
        out[:, :, c] = np.where(comb_a > 1e-4, (out[:, :, c] * out_a + 18.0 * sh_a * (1.0 - out_a)) / np.maximum(1e-4, comb_a), 0)
    out[:, :, 3] = comb_a * 255.0
    return out


def make_comic_button(w=256, h=112, top_hex="FFE34A", bot_hex="E5A11A",
                      hi_hex="FFF7A8", sh_hex="9E630C", seed=21):
    """1_20mb.mp4 招牌漫画切痕大按钮（粗焦墨外框 + 顶部高光条 + 底部厚重暗边 + 边缘微刻痕）。"""
    pad = 8
    notches = [
        (w * 0.16, pad + 1, 4.5, 4.0),
        (w * 0.82, h - pad - 1, 5.0, 4.5),
    ]
    sdf = organic_rect_sdf(w, h, pad, radius=10, wobble_amp=1.0, notch_list=notches, seed=seed)
    noise = fbm_noise(h, w, seed=seed + 50, scales=(4, 12, 28))

    c_top = np.array(hex_rgb(top_hex), dtype=np.float32)
    c_bot = np.array(hex_rgb(bot_hex), dtype=np.float32)
    c_hi = np.array(hex_rgb(hi_hex), dtype=np.float32)
    c_sh = np.array(hex_rgb(sh_hex), dtype=np.float32)
    ink = np.array(INK_DEEP[:3], dtype=np.float32)

    yy = np.linspace(0.0, 1.0, h, dtype=np.float32)[:, None]
    ygrid = np.broadcast_to(yy, (h, w))

    rgb = c_top[None, None, :] * (1.0 - ygrid[:, :, None]) + c_bot[None, None, :] * ygrid[:, :, None]
    rgb += (noise - 0.5)[:, :, None] * 14.0

    # 顶部赛璐璐亮带（漫画按钮灵魂！）
    top_bevel = np.clip(1.0 - np.abs(ygrid - 0.19) / 0.08, 0.0, 1.0) * 0.65
    rgb = rgb * (1.0 - top_bevel[:, :, None]) + c_hi[None, None, :] * top_bevel[:, :, None]

    # 底部厚实立体倒角暗带
    bot_bevel = np.clip((ygrid - 0.76) / 0.14, 0.0, 1.0) * 0.78
    rgb = rgb * (1.0 - bot_bevel[:, :, None]) + c_sh[None, None, :] * bot_bevel[:, :, None]

    # 粗焦墨描边（4.5px）
    border_w = 4.6
    ink_mask = np.clip((sdf + border_w) * 0.9, 0.0, 1.0)
    rgb = rgb * (1.0 - ink_mask[:, :, None]) + ink[None, None, :] * ink_mask[:, :, None]

    alpha = np.clip(0.8 - sdf, 0.0, 1.0)
    out = np.zeros((h, w, 4), dtype=np.float32)
    out[:, :, :3] = np.clip(rgb, 0, 255)
    out[:, :, 3] = alpha * 255.0

    # 底部硬朗漫画投影 4px
    sh_sdf = np.roll(sdf, 4, axis=0)
    sh_a = np.clip(0.8 - sh_sdf, 0.0, 1.0) * 0.42
    oa = out[:, :, 3] / 255.0
    ca = oa + sh_a * (1.0 - oa)
    for c in range(3):
        out[:, :, c] = np.where(ca > 1e-4, (out[:, :, c] * oa + 16.0 * sh_a * (1.0 - oa)) / np.maximum(1e-4, ca), 0)
    out[:, :, 3] = ca * 255.0
    return out


def make_wood_header(w=256, h=84):
    """古木弹窗顶栏（深棕木纹 + 两端铆钉/雕槽 + 焦墨粗边，对标《世界之树》《自动战斗》标题木牌）。"""
    pad = 5
    sdf = organic_rect_sdf(w, h, pad, radius=6, wobble_amp=0.8, seed=31)
    noise = fbm_noise(h, w, seed=131, scales=(3, 18, 48))
    # 横向拉伸拉出真实木纹
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    wood_streak = np.sin(yy * 0.42 + noise * 6.5) * 0.5 + 0.5

    c1 = np.array(hex_rgb("543F2F"), dtype=np.float32)
    c2 = np.array(hex_rgb("3B2A1E"), dtype=np.float32)
    ink = np.array(INK_DEEP[:3], dtype=np.float32)

    rgb = c2[None, None, :] * (1.0 - wood_streak[:, :, None] * 0.65) + c1[None, None, :] * (wood_streak[:, :, None] * 0.65)
    # 顶边暖棕木高光 + 底边阴影
    yg = yy / max(1, h - 1)
    rgb += np.clip(1.0 - yg / 0.20, 0.0, 1.0)[:, :, None] * 24.0
    rgb -= np.clip((yg - 0.78) / 0.22, 0.0, 1.0)[:, :, None] * 28.0

    ink_mask = np.clip((sdf + 4.2) * 0.9, 0.0, 1.0)
    rgb = rgb * (1.0 - ink_mask[:, :, None]) + ink[None, None, :] * ink_mask[:, :, None]

    out = np.zeros((h, w, 4), dtype=np.float32)
    out[:, :, :3] = np.clip(rgb, 0, 255)
    out[:, :, 3] = np.clip(0.8 - sdf, 0.0, 1.0) * 255.0
    return out


def make_stone_trim(w=512, h=28):
    """1_20mb.mp4 招牌雕刻石砖横饰条（战场↔技能带 / 任务带↔底栏的建筑级分界！）。"""
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    noise = fbm_noise(h, w, seed=44, scales=(3, 8, 18))
    arr = np.zeros((h, w, 4), dtype=np.float32)

    # 底层焦墨描边带
    arr[:, :, :3] = INK_DEEP[:3]
    arr[:, :, 3] = 255.0

    # 绘制不等宽的手绘古石块（带顶部受光高光 + 底部阴影 + 石缝墨线）
    bricks = [0, 56, 128, 186, 258, 326, 392, 456, 512]
    top_col = np.array(hex_rgb("8F7B62"), dtype=np.float32)
    mid_col = np.array(hex_rgb("6D5B47"), dtype=np.float32)
    bot_col = np.array(hex_rgb("4A3C2E"), dtype=np.float32)

    for i in range(len(bricks) - 1):
        x0 = bricks[i] + 3
        x1 = bricks[i + 1] - 2
        if x1 <= x0:
            continue
        tint = 1.0 + ((i * 37 % 7) - 3) * 0.035
        for y in range(4, h - 4):
            t = (y - 4) / max(1.0, (h - 9))
            if t < 0.28:
                c = top_col * tint
            elif t < 0.78:
                c = mid_col * tint
            else:
                c = bot_col * tint
            arr[y, x0:x1, :3] = c + (noise[y, x0:x1, None] - 0.5) * 22.0
        # 石块左边缘极细亮边
        arr[4:h - 4, x0:min(x0 + 2, x1), :3] += 18.0
    return arr


def make_textured_band(w, h, top_hex, bot_hex, seed, top_line=True, bot_line=True, vignette=0.14):
    """带宣纸/旧革细腻纹理与微暗角的横幅背景（技能带 / 装备宣纸区 / 底栏木纹）。"""
    noise = fbm_noise(h, w, seed=seed, scales=(6, 18, 42, 90))
    c_top = np.array(hex_rgb(top_hex), dtype=np.float32)
    c_bot = np.array(hex_rgb(bot_hex), dtype=np.float32)
    yy = np.broadcast_to(np.linspace(0.0, 1.0, h, dtype=np.float32)[:, None], (h, w))
    xx = np.broadcast_to(np.linspace(-1.0, 1.0, w, dtype=np.float32)[None, :], (h, w))
    rgb = c_top[None, None, :] * (1.0 - yy[:, :, None]) + c_bot[None, None, :] * yy[:, :, None]
    rgb = rgb + (noise - 0.5)[:, :, None] * 18.0
    # 左右柔和暗角 + 顶部微凹阴影
    vig = (xx ** 2) * vignette + np.exp(-yy * 14.0) * 0.14
    rgb *= (1.0 - vig[:, :, None])
    if top_line:
        rgb[:3, :, :] = INK_DEEP[:3]
    if bot_line:
        rgb[-3:, :, :] = INK_DEEP[:3]
    out = np.zeros((h, w, 4), dtype=np.float32)
    out[:, :, :3] = np.clip(rgb, 0, 255)
    out[:, :, 3] = 255.0
    return out


def make_slot_empty(w=160, h=160):
    """凹陷暖羊皮纸装备空槽（柔暖凹槽内阴影 + 细焦墨微边，无刺眼厚框，方便叠加装备剪影）。"""
    pad = 4
    sdf = organic_rect_sdf(w, h, pad, radius=9, wobble_amp=0.6, seed=61)
    noise = fbm_noise(h, w, seed=161, scales=(4, 14, 30))

    base = np.array(hex_rgb("C7B69B"), dtype=np.float32)
    deep = np.array(hex_rgb("B29F82"), dtype=np.float32)
    hi = np.array(hex_rgb("DDD0B8"), dtype=np.float32)
    rim = np.array(hex_rgb("8E7C64"), dtype=np.float32)

    yy = np.linspace(0.0, 1.0, h, dtype=np.float32)[:, None]
    ygrid = np.broadcast_to(yy, (h, w))
    # 上凹阴、下微亮，制造实体纸面压印凹槽感！
    rgb = deep[None, None, :] * np.clip(1.0 - ygrid * 1.4, 0.0, 1.0)[:, :, None] + base[None, None, :] * np.clip(ygrid * 1.4, 0.0, 1.0)[:, :, None]
    rgb += (noise - 0.5)[:, :, None] * 12.0

    # 内凹顶部软阴影
    in_sh = np.clip((-sdf - 2.0) / 14.0, 0.0, 1.0)
    rgb = rgb * (0.88 + 0.12 * in_sh[:, :, None])
    # 底缘 2px 亮线表现纸槽斜坡
    bot_hi = np.clip((ygrid - 0.90) / 0.08, 0.0, 1.0) * 0.45
    rgb = rgb * (1.0 - bot_hi[:, :, None]) + hi[None, None, :] * bot_hi[:, :, None]

    # 细边框（2.6px 暖深褐）
    rim_m = np.clip((sdf + 2.8) * 0.9, 0.0, 1.0)
    rgb = rgb * (1.0 - rim_m[:, :, None]) + rim[None, None, :] * rim_m[:, :, None]

    out = np.zeros((h, w, 4), dtype=np.float32)
    out[:, :, :3] = np.clip(rgb, 0, 255)
    out[:, :, 3] = np.clip(0.8 - sdf, 0.0, 1.0) * 255.0
    return out


def make_slot_equipped_base(w=160, h=160):
    """已穿戴装备品阶染色底座（灰度模板，运行时按品阶染色：顶部柔光晕 + 纸肌理 + 焦墨细边 + 内亮高光框！）。"""
    pad = 4
    sdf = organic_rect_sdf(w, h, pad, radius=10, wobble_amp=0.7, seed=62)
    noise = fbm_noise(h, w, seed=162, scales=(4, 14, 30))
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    nx = (xx - w * 0.5) / (w * 0.5)
    ny = (yy - h * 0.5) / (h * 0.5)
    rad = np.sqrt(nx * nx + ny * ny)

    # 中心明亮柔和渐暗到边缘（水彩光晕质感，绝非死平色块！）
    val = 232.0 - rad * 44.0 + (0.5 - ny) * 18.0 + (noise - 0.5) * 18.0
    # 内侧一圈清透白亮镶边（距外框 4~8px）
    inner_glow = np.clip(1.0 - np.abs((-sdf) - 6.5) / 3.2, 0.0, 1.0) * 42.0
    val = np.clip(val + inner_glow, 110, 255)

    # 最外层 3.2px 深焦墨（在乘法染色下保持深沉厚描边）
    ink_m = np.clip((sdf + 3.4) * 0.95, 0.0, 1.0)
    val = val * (1.0 - ink_m) + 34.0 * ink_m

    out = np.zeros((h, w, 4), dtype=np.float32)
    out[:, :, 0] = val
    out[:, :, 1] = val
    out[:, :, 2] = val
    out[:, :, 3] = np.clip(0.8 - sdf, 0.0, 1.0) * 255.0
    return out


def make_slot_frame_overlay(w=160, h=160):
    """装备槽外叠粗墨边框 + 四角古风刻痕亮角（不随底色变脏，保持永久锐利焦墨轮廓！）。"""
    pad = 4
    sdf = organic_rect_sdf(w, h, pad, radius=10, wobble_amp=0.7, seed=62)
    out = np.zeros((h, w, 4), dtype=np.float32)

    # 仅保留外环描边 (sdf ∈ [-3.6, 0.8]) + 内极细白光边 (sdf ∈ [-6.5, -3.8])
    outer_a = np.clip(0.8 - sdf, 0.0, 1.0) * np.clip((sdf + 3.8) * 1.1, 0.0, 1.0)
    inner_a = np.clip(1.0 - np.abs(sdf + 5.2) / 1.4, 0.0, 1.0) * 0.42

    comb_a = np.clip(outer_a + inner_a, 0.0, 1.0)
    ink = np.array(INK_DEEP[:3], dtype=np.float32)
    hi = np.array([255.0, 248.0, 228.0], dtype=np.float32)
    for c in range(3):
        out[:, :, c] = np.where(comb_a > 1e-4, (ink[c] * outer_a + hi[c] * inner_a) / np.maximum(1e-4, comb_a), 0)
    out[:, :, 3] = comb_a * 255.0
    return out


def make_skill_socket(sz=192):
    """1_20mb.mp4 招牌四向尖饰古铜圆章技能底座（上下左右微出尖角 + 焦墨外廓 + 古铜浮雕环）。"""
    yy, xx = np.mgrid[0:sz, 0:sz].astype(np.float32)
    cx = cy = (sz - 1) * 0.5
    dx, dy = xx - cx, yy - cy
    r = np.sqrt(dx * dx + dy * dy) / (sz * 0.44)
    ang = np.arctan2(dy, dx)

    # 4向菱形微尖饰（在 0, 90, 180, 270 度处优雅凸起，与 1_20mb.mp4 技能槽如出一辙！）
    finial = (np.abs(np.cos(ang * 2.0)) ** 7.0) * 0.095
    outer_r = 0.94 + finial
    sdf = (r - outer_r) * (sz * 0.44)

    noise = fbm_noise(sz, sz, seed=77, scales=(4, 10, 24))
    light = (-dx / (sz * 0.5)) * 0.55 + (-dy / (sz * 0.5)) * 0.65

    bronze_hi = np.array(hex_rgb("E2BA74"), dtype=np.float32)
    bronze_mid = np.array(hex_rgb("8F6A3F"), dtype=np.float32)
    bronze_sh = np.array(hex_rgb("473320"), dtype=np.float32)
    well_col = np.array(hex_rgb("2A211A"), dtype=np.float32)
    ink = np.array(INK_DEEP[:3], dtype=np.float32)

    lt = np.clip(light * 0.5 + 0.5, 0.0, 1.0)
    ring_rgb = bronze_sh[None, None, :] * (1.0 - lt[:, :, None]) + bronze_mid[None, None, :] * lt[:, :, None]
    spec = np.clip((lt - 0.65) / 0.35, 0.0, 1.0)
    ring_rgb = ring_rgb * (1.0 - spec[:, :, None] * 0.7) + bronze_hi[None, None, :] * (spec[:, :, None] * 0.7)
    ring_rgb += (noise - 0.5)[:, :, None] * 18.0

    # 内凹暗槽 (r < 0.78)
    in_well = np.clip((0.79 - r) * 32.0, 0.0, 1.0)
    rgb = ring_rgb * (1.0 - in_well[:, :, None]) + well_col[None, None, :] * in_well[:, :, None]

    # 内圈细墨线 (r ≈ 0.78) + 外圈粗墨线
    inner_ink = np.clip(1.0 - np.abs(r - 0.79) / 0.032, 0.0, 1.0)
    outer_ink = np.clip((sdf + 4.8) * 0.85, 0.0, 1.0)
    ink_m = np.maximum(inner_ink, outer_ink)
    rgb = rgb * (1.0 - ink_m[:, :, None]) + ink[None, None, :] * ink_m[:, :, None]

    out = np.zeros((sz, sz, 4), dtype=np.float32)
    out[:, :, :3] = np.clip(rgb, 0, 255)
    out[:, :, 3] = np.clip(0.8 - sdf, 0.0, 1.0) * 255.0
    return out


def make_close_x(sz=96):
    """1_20mb.mp4 标志性朱红手绘方块「×」关闭印章钮。"""
    pad = 8
    notches = [(sz * 0.25, pad + 1, 3.5, 3.5), (sz - pad - 1, sz * 0.72, 3.5, 3.5)]
    sdf = organic_rect_sdf(sz, sz, pad, radius=9, wobble_amp=1.0, notch_list=notches, seed=91)
    yy, xx = np.mgrid[0:sz, 0:sz].astype(np.float32)
    yg = yy / max(1, sz - 1)

    top_c = np.array(hex_rgb("E2534D"), dtype=np.float32)
    bot_c = np.array(hex_rgb("A62626"), dtype=np.float32)
    ink = np.array(INK_DEEP[:3], dtype=np.float32)
    rgb = top_c[None, None, :] * (1.0 - yg[:, :, None]) + bot_c[None, None, :] * yg[:, :, None]
    # 顶部高光条
    rgb += np.clip(1.0 - np.abs(yg - 0.20) / 0.07, 0.0, 1.0)[:, :, None] * 35.0
    ink_m = np.clip((sdf + 4.5) * 0.9, 0.0, 1.0)
    rgb = rgb * (1.0 - ink_m[:, :, None]) + ink[None, None, :] * ink_m[:, :, None]

    out = np.zeros((sz, sz, 4), dtype=np.float32)
    out[:, :, :3] = np.clip(rgb, 0, 255)
    out[:, :, 3] = np.clip(0.8 - sdf, 0.0, 1.0) * 255.0
    im = Image.fromarray(out.astype(np.uint8), "RGBA")

    # 叠加粗手绘黑 X
    d = ImageDraw.Draw(im)
    m = 27
    d.line([(m, m), (sz - m, sz - m)], fill=INK_DEEP, width=12)
    d.line([(sz - m, m), (m, sz - m)], fill=INK_DEEP, width=12)
    # 轻微倾斜 -4 度增强漫画活泼感！
    im = im.rotate(-4, resample=Image.BICUBIC, expand=False)
    return np.asarray(im, dtype=np.float32)


def make_avatar_frame(sz=192):
    """左上侠客方框古铜鎏金厚墨头像框（带四角雕纹、高光倒角，内部透明镂空叠头像）。"""
    pad = 6
    sdf_out = organic_rect_sdf(sz, sz, pad, radius=12, wobble_amp=0.8, seed=103)
    sdf_in = organic_rect_sdf(sz, sz, pad + 16, radius=6, wobble_amp=0.5, seed=104)
    yy, xx = np.mgrid[0:sz, 0:sz].astype(np.float32)
    lt = np.clip((-(xx - sz * 0.5) * 0.5 - (yy - sz * 0.5) * 0.7) / (sz * 0.6) + 0.55, 0.0, 1.0)

    g_hi = np.array(hex_rgb("F6D27C"), dtype=np.float32)
    g_mid = np.array(hex_rgb("B58238"), dtype=np.float32)
    g_sh = np.array(hex_rgb("593D1A"), dtype=np.float32)
    ink = np.array(INK_DEEP[:3], dtype=np.float32)

    rgb = g_sh[None, None, :] * (1.0 - lt[:, :, None]) + g_mid[None, None, :] * lt[:, :, None]
    hi_m = np.clip((lt - 0.62) / 0.38, 0.0, 1.0)
    rgb = rgb * (1.0 - hi_m[:, :, None] * 0.75) + g_hi[None, None, :] * (hi_m[:, :, None] * 0.75)

    # 内外粗墨边
    outer_ink = np.clip((sdf_out + 4.5) * 0.9, 0.0, 1.0)
    inner_ink = np.clip((4.0 - sdf_in) * 0.9, 0.0, 1.0)
    ink_m = np.maximum(outer_ink, inner_ink)
    rgb = rgb * (1.0 - ink_m[:, :, None]) + ink[None, None, :] * ink_m[:, :, None]

    # 仅保留外框环形，内部透明
    frame_a = np.clip(0.8 - sdf_out, 0.0, 1.0) * np.clip(sdf_in + 0.8, 0.0, 1.0)
    out = np.zeros((sz, sz, 4), dtype=np.float32)
    out[:, :, :3] = np.clip(rgb, 0, 255)
    out[:, :, 3] = frame_a * 255.0
    return out


def make_bar_frame(w=256, h=48):
    """粗墨描边立体血条/怒气/经验条外槽框（9-slice，深暗底+粗黑边+内微高光）。"""
    pad = 3
    sdf = organic_rect_sdf(w, h, pad, radius=6, wobble_amp=0.5, seed=111)
    yy = np.linspace(0.0, 1.0, h, dtype=np.float32)[:, None]
    ygrid = np.broadcast_to(yy, (h, w))
    bg = np.array(hex_rgb("211712"), dtype=np.float32)
    ink = np.array(INK_DEEP[:3], dtype=np.float32)
    rgb = np.broadcast_to(bg[None, None, :], (h, w, 3)).copy()
    rgb += np.clip((ygrid - 0.6) * 24.0, 0.0, 12.0)[:, :, None]
    ink_m = np.clip((sdf + 4.2) * 0.95, 0.0, 1.0)
    rgb = rgb * (1.0 - ink_m[:, :, None]) + ink[None, None, :] * ink_m[:, :, None]
    out = np.zeros((h, w, 4), dtype=np.float32)
    out[:, :, :3] = np.clip(rgb, 0, 255)
    out[:, :, 3] = np.clip(0.8 - sdf, 0.0, 1.0) * 255.0
    return out


def make_bar_fill_gloss(w=128, h=36):
    """带漫画顶部高光条与底部暗部的彩色填充条灰度模板（运行时可任意染色！）。"""
    yy = np.linspace(0.0, 1.0, h, dtype=np.float32)[:, None]
    ygrid = np.broadcast_to(yy, (h, w))
    val = np.full((h, w), 226.0, dtype=np.float32)
    val += np.clip(1.0 - np.abs(ygrid - 0.24) / 0.14, 0.0, 1.0) * 29.0
    val -= np.clip((ygrid - 0.72) / 0.28, 0.0, 1.0) * 58.0
    out = np.zeros((h, w, 4), dtype=np.float32)
    out[:, :, :3] = np.clip(val[:, :, None], 0, 255)
    out[:, :, 3] = 255.0
    return out


def make_brush_ribbon(w=256, h=52, hex_col="1F1713", alpha_max=0.84):
    """顶部货币条 / 战力背后的手绘刷墨短带（左右微斜收笔，彻底取代死板胶囊！）。"""
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    nx = xx / max(1, w - 1)
    ny = yy / max(1, h - 1)
    noise = fbm_noise(h, w, seed=121, scales=(4, 12, 26))

    # 右端斜切收笔 + 轻微毛笔飞白边缘
    right_edge = 0.94 - ny * 0.07 + (noise - 0.5) * 0.04
    left_edge = 0.05 + (1.0 - ny) * 0.03 + (noise - 0.5) * 0.02
    top_edge = 0.10 + (noise - 0.5) * 0.06
    bot_edge = 0.90 + (noise - 0.5) * 0.06

    a_l = np.clip((nx - left_edge) * 28.0, 0.0, 1.0)
    a_r = np.clip((right_edge - nx) * 24.0, 0.0, 1.0)
    a_t = np.clip((ny - top_edge) * 18.0, 0.0, 1.0)
    a_b = np.clip((bot_edge - ny) * 18.0, 0.0, 1.0)
    alpha = a_l * a_r * a_t * a_b * alpha_max

    col = np.array(hex_rgb(hex_col), dtype=np.float32)
    out = np.zeros((h, w, 4), dtype=np.float32)
    out[:, :, :3] = np.clip(col[None, None, :] + (noise - 0.5)[:, :, None] * 16.0, 0, 255)
    out[:, :, 3] = alpha * 255.0
    return out


def make_quest_ribbon(w=420, h=86, base_hex="D2C2A2", edge_hex="A79472", ready=False):
    """单行主线任务宣纸横带（仿 1_20mb.mp4 底部左侧任务卷轴带：做旧宣纸纹理 + 细墨边 + 撕边尾）。"""
    pad = 4
    notches = [(w - pad - 1, h * 0.35, 5.0, 4.0), (w * 0.65, h - pad - 1, 3.5, 4.5)]
    sdf = organic_rect_sdf(w, h, pad, radius=6, wobble_amp=0.8, notch_list=notches, seed=141 if not ready else 142)
    noise = fbm_noise(h, w, seed=241, scales=(4, 12, 28))

    b = np.array(hex_rgb(base_hex), dtype=np.float32)
    e = np.array(hex_rgb(edge_hex), dtype=np.float32)
    xx = np.broadcast_to(np.linspace(0.0, 1.0, w, dtype=np.float32)[None, :], (h, w))
    rgb = b[None, None, :] * (1.0 - xx[:, :, None] * 0.25) + e[None, None, :] * (xx[:, :, None] * 0.25)
    rgb = rgb + (noise - 0.5)[:, :, None] * 16.0
    if ready:
        # 可领奖时泛出柔和鎏金光晕！
        gold = np.array(hex_rgb("FFE066"), dtype=np.float32)
        in_ring = np.clip(1.0 - np.abs((-sdf) - 5.5) / 4.0, 0.0, 1.0)
        rgb = rgb * (1.0 - in_ring[:, :, None] * 0.65) + gold[None, None, :] * (in_ring[:, :, None] * 0.65)

    border_col = np.array(hex_rgb("D9A338") if ready else hex_rgb("6B5943"), dtype=np.float32)
    rim_m = np.clip((sdf + 3.2) * 0.9, 0.0, 1.0)
    rgb = rgb * (1.0 - rim_m[:, :, None]) + border_col[None, None, :] * rim_m[:, :, None]

    out = np.zeros((h, w, 4), dtype=np.float32)
    out[:, :, :3] = np.clip(rgb, 0, 255)
    out[:, :, 3] = np.clip(0.8 - sdf, 0.0, 1.0) * 255.0
    return out


def make_talent_bg(w=540, h=420):
    """武学殿心法树古铜羊皮殿堂暗纹底图（对标 ref_00_02_17.png：中央暖金光晕 + 同心古韵门拱几何暗纹 + 四周沉墨暗角）。"""
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    nx = (xx - w * 0.5) / (w * 0.5)
    ny = (yy - h * 0.45) / (h * 0.55)
    rad = np.sqrt(nx * nx * 0.85 + ny * ny)
    noise = fbm_noise(h, w, seed=188, scales=(6, 18, 44))

    center_c = np.array(hex_rgb("7A5D36"), dtype=np.float32)
    edge_c = np.array(hex_rgb("35271A"), dtype=np.float32)
    t = np.clip(rad * 0.88, 0.0, 1.0) ** 1.15
    rgb = center_c[None, None, :] * (1.0 - t[:, :, None]) + edge_c[None, None, :] * t[:, :, None]
    rgb += (noise - 0.5)[:, :, None] * 14.0

    # 古风建筑拱门/八卦淡暗纹
    ring1 = np.clip(1.0 - np.abs(rad - 0.46) / 0.02, 0.0, 1.0) * 14.0
    ring2 = np.clip(1.0 - np.abs(rad - 0.78) / 0.025, 0.0, 1.0) * 12.0
    diamond = np.clip(1.0 - np.abs((np.abs(nx) * 0.8 + np.abs(ny) * 0.9) - 0.58) / 0.02, 0.0, 1.0) * 12.0
    axis_v = np.clip(1.0 - np.abs(nx) / 0.012, 0.0, 1.0) * 8.0 * (1.0 - t)
    rgb += (ring1 + ring2 + diamond + axis_v)[:, :, None]

    out = np.zeros((h, w, 4), dtype=np.float32)
    out[:, :, :3] = np.clip(rgb, 0, 255)
    out[:, :, 3] = 255.0
    return out


def make_hex_node(sz=128, active=False):
    """心法树六边形小天赋槽（对标 ref_00_02_17.png 左右支路六角槽）。"""
    yy, xx = np.mgrid[0:sz, 0:sz].astype(np.float32)
    cx = cy = (sz - 1) * 0.5
    px = np.abs(xx - cx) / (sz * 0.42)
    py = np.abs(yy - cy) / (sz * 0.42)
    # 竖尖六边形 SDF
    hex_d = np.maximum(px * 0.866025 + py * 0.5, py) - 0.92
    sdf = hex_d * (sz * 0.42)

    fill_c = np.array(hex_rgb("8F6528") if active else hex_rgb("463D36"), dtype=np.float32)
    rim_c = np.array(hex_rgb("F5C542") if active else hex_rgb("786B5D"), dtype=np.float32)
    ink = np.array(INK_DEEP[:3], dtype=np.float32)

    rgb = np.broadcast_to(fill_c[None, None, :], (sz, sz, 3)).copy()
    # 内圈亮边
    rim_m = np.clip((sdf + 8.5) * 0.9, 0.0, 1.0)
    rgb = rgb * (1.0 - rim_m[:, :, None]) + rim_c[None, None, :] * rim_m[:, :, None]
    ink_m = np.clip((sdf + 3.8) * 0.9, 0.0, 1.0)
    rgb = rgb * (1.0 - ink_m[:, :, None]) + ink[None, None, :] * ink_m[:, :, None]

    out = np.zeros((sz, sz, 4), dtype=np.float32)
    out[:, :, :3] = np.clip(rgb, 0, 255)
    out[:, :, 3] = np.clip(0.8 - sdf, 0.0, 1.0) * 255.0
    return out


def make_hex_tab(w=210, h=70, active=False):
    """武学殿底部切角六边形子页签（对标 ref_00_02_17.png 底部【天赋/被动/刻印/共鸣】金/石六角按钮）。"""
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    cx, cy = (w - 1) * 0.5, (h - 1) * 0.5
    px = np.abs(xx - cx)
    py = np.abs(yy - cy)
    hw, hh = cx - 6.0, cy - 5.0
    cut = hh * 0.85
    # 左右尖切角六边形
    d_box = np.maximum(px - hw, py - hh)
    d_diag = ((px - (hw - cut)) + py) * 0.7071 - cut * 0.7071
    sdf = np.maximum(d_box, d_diag)

    top_c = np.array(hex_rgb("FFE052" if active else "958A7E"), dtype=np.float32)
    bot_c = np.array(hex_rgb("DC9B1E" if active else "685E54"), dtype=np.float32)
    ink = np.array(INK_DEEP[:3], dtype=np.float32)
    yg = yy / max(1, h - 1)
    rgb = top_c[None, None, :] * (1.0 - yg[:, :, None]) + bot_c[None, None, :] * yg[:, :, None]
    rgb += np.clip(1.0 - np.abs(yg - 0.22) / 0.09, 0.0, 1.0)[:, :, None] * (32.0 if active else 18.0)

    ink_m = np.clip((sdf + 4.0) * 0.9, 0.0, 1.0)
    rgb = rgb * (1.0 - ink_m[:, :, None]) + ink[None, None, :] * ink_m[:, :, None]

    out = np.zeros((h, w, 4), dtype=np.float32)
    out[:, :, :3] = np.clip(rgb, 0, 255)
    out[:, :, 3] = np.clip(0.8 - sdf, 0.0, 1.0) * 255.0
    return out


def make_toggle_assets():
    """真实漫画描边滑动开关（底槽 + 圆形拉钮 + 勾选框 + 升降箭头 + 光泽红点 + 放射光辉）。"""
    # 1. Toggle track (124x56)
    w, h = 124, 56
    sdf = organic_rect_sdf(w, h, 4, radius=24, wobble_amp=0.4, seed=201)
    out = np.zeros((h, w, 4), dtype=np.float32)
    val = np.full((h, w), 235.0, dtype=np.float32)
    ink_m = np.clip((sdf + 3.5) * 0.95, 0.0, 1.0)
    val = val * (1.0 - ink_m) + 32.0 * ink_m
    out[:, :, :3] = val[:, :, None]
    out[:, :, 3] = np.clip(0.8 - sdf, 0.0, 1.0) * 255.0
    save_rgba(out, UI_OUT / "ui_toggle_track.png")

    # 2. Toggle thumb (52x52)
    sz = 52
    yy, xx = np.mgrid[0:sz, 0:sz].astype(np.float32)
    r = np.sqrt((xx - 25.5) ** 2 + (yy - 25.5) ** 2)
    sdf = r - 21.0
    lt = np.clip((-(xx - 25.5) * 0.4 - (yy - 25.5) * 0.7) / 22.0 + 0.6, 0.0, 1.0)
    rgb = np.zeros((sz, sz, 3), dtype=np.float32)
    c_hi = np.array(hex_rgb("FFF7DF"), dtype=np.float32)
    c_lo = np.array(hex_rgb("CDBB98"), dtype=np.float32)
    ink = np.array(INK_DEEP[:3], dtype=np.float32)
    rgb = c_lo[None, None, :] * (1.0 - lt[:, :, None]) + c_hi[None, None, :] * lt[:, :, None]
    ink_m = np.clip((sdf + 3.2) * 0.95, 0.0, 1.0)
    rgb = rgb * (1.0 - ink_m[:, :, None]) + ink[None, None, :] * ink_m[:, :, None]
    out = np.zeros((sz, sz, 4), dtype=np.float32)
    out[:, :, :3] = rgb
    out[:, :, 3] = np.clip(0.8 - sdf, 0.0, 1.0) * 255.0
    save_rgba(out, UI_OUT / "ui_toggle_thumb.png")

    # 3. Checkbox off & on (48x48)
    for is_on, fname in [(False, "ui_checkbox_off.png"), (True, "ui_checkbox_on.png")]:
        im = Image.new("RGBA", (48, 48), (0, 0, 0, 0))
        d = ImageDraw.Draw(im)
        bg = (48, 152, 92, 255) if is_on else (52, 42, 34, 255)
        d.rounded_rectangle([4, 4, 43, 43], radius=8, fill=bg, outline=INK_DEEP, width=4)
        if is_on:
            d.line([(13, 24), (21, 33), (36, 15)], fill=(255, 248, 224, 255), width=6, joint="curve")
        im.save(UI_OUT / fname)

    # 4. Stat Up / Down arrows (40x40)
    for is_up, fname in [(True, "ui_arrow_up.png"), (False, "ui_arrow_down.png")]:
        im = Image.new("RGBA", (40, 40), (0, 0, 0, 0))
        d = ImageDraw.Draw(im)
        col = (46, 186, 78, 255) if is_up else (218, 56, 56, 255)
        if is_up:
            pts = [(20, 4), (35, 21), (26, 21), (26, 35), (14, 35), (14, 21), (5, 21)]
        else:
            pts = [(20, 35), (35, 18), (26, 18), (26, 4), (14, 4), (14, 18), (5, 18)]
        d.polygon(pts, fill=col, outline=INK_DEEP)
        d.line(pts + [pts[0]], fill=INK_DEEP, width=3, joint="curve")
        im.save(UI_OUT / fname)

    # 5. Crisp commercial glossy RedDot (44x44)
    sz = 44
    yy, xx = np.mgrid[0:sz, 0:sz].astype(np.float32)
    r = np.sqrt((xx - 21.5) ** 2 + (yy - 21.5) ** 2)
    out = np.zeros((sz, sz, 4), dtype=np.float32)
    c_main = np.array(hex_rgb("F02E2E"), dtype=np.float32)
    c_hi = np.array(hex_rgb("FF968E"), dtype=np.float32)
    c_rim = np.array(hex_rgb("FFF7DF"), dtype=np.float32)
    ink = np.array(INK_DEEP[:3], dtype=np.float32)
    spec = np.exp(-(((xx - 16.5) ** 2 + (yy - 15.0) ** 2) / 28.0))
    rgb = c_main[None, None, :] * (1.0 - spec[:, :, None] * 0.7) + c_hi[None, None, :] * (spec[:, :, None] * 0.7)
    # 白金细边 + 外墨线
    w_rim = np.clip((r - 13.5) / 1.5, 0.0, 1.0) * np.clip((17.5 - r) / 1.2, 0.0, 1.0)
    rgb = rgb * (1.0 - w_rim[:, :, None]) + c_rim[None, None, :] * w_rim[:, :, None]
    o_ink = np.clip((r - 16.5) / 1.2, 0.0, 1.0)
    rgb = rgb * (1.0 - o_ink[:, :, None]) + ink[None, None, :] * o_ink[:, :, None]
    out[:, :, :3] = rgb
    out[:, :, 3] = np.clip((19.5 - r) * 1.2, 0.0, 1.0) * 255.0
    save_rgba(out, UI_OUT / "ui_red_dot.png")

    # 6. Radiant Sunburst for Victory & Reward Toasts (256x256)
    sz = 256
    yy, xx = np.mgrid[0:sz, 0:sz].astype(np.float32)
    nx = (xx - sz * 0.5) / (sz * 0.5)
    ny = (yy - sz * 0.5) / (sz * 0.5)
    r = np.sqrt(nx * nx + ny * ny)
    ang = np.arctan2(ny, nx)
    rays = 0.5 + 0.5 * np.cos(ang * 14.0)
    rays = rays ** 2.2
    core = np.clip(1.0 - r * 1.05, 0.0, 1.0) ** 1.6
    alpha = np.clip((rays * 0.65 + 0.35) * core, 0.0, 1.0)
    out = np.zeros((sz, sz, 4), dtype=np.float32)
    out[:, :, 0] = 255.0
    out[:, :, 1] = 224.0 + 31.0 * core
    out[:, :, 2] = 110.0 + 135.0 * (core ** 2)
    out[:, :, 3] = alpha * 255.0
    save_rgba(out, UI_OUT / "ui_rayburst.png")

    # 7. Crisp hard-inked circular wave progress node (48x48, tintable white core + thick dark ink rim!)
    sz = 48
    yy, xx = np.mgrid[0:sz, 0:sz].astype(np.float32)
    r = np.sqrt((xx - 23.5) ** 2 + (yy - 23.5) ** 2)
    sdf = r - 19.5
    spec = np.exp(-(((xx - 18.0) ** 2 + (yy - 16.0) ** 2) / 36.0))
    val = np.clip(218.0 + spec * 37.0 - np.clip((r - 12.0) / 8.0, 0.0, 1.0) * 32.0, 140.0, 255.0)
    ink_m = np.clip((sdf + 4.2) * 0.95, 0.0, 1.0)
    out = np.zeros((sz, sz, 4), dtype=np.float32)
    for c in range(3):
        out[:, :, c] = val * (1.0 - ink_m) + float(INK_DEEP[c]) * ink_m
    out[:, :, 3] = np.clip(0.8 - sdf, 0.0, 1.0) * 255.0
    save_rgba(out, UI_OUT / "ui_wave_dot.png")


def make_slot_silhouettes():
    """
    绘制 12 个清晰的武侠装备空槽单色线稿剪影（对标 ref_00_00_43.png / ref_00_03_00.png）：
    0重剑, 1冠笠, 2武服, 3护肩, 4护臂, 5快靴, 6剑翼, 7腰带, 8玉佩, 9扳指, 10符箓, 11道印
    使用 2x 超采样抗锯齿 + 暖墨褐半透明笔触，叠在空槽凹底上优雅大气！
    """
    line_c = (118, 102, 82, 185)
    fill_c = (158, 141, 118, 95)

    def canvas(w=256, h=256):
        im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        return im, ImageDraw.Draw(im)

    def finish(im, name, target=(128, 128)):
        im.resize(target, Image.LANCZOS).save(UI_OUT / f"ui_sil_{name}.png")

    # 0. 重剑 (tall 160x280 -> 80x140)
    im, d = canvas(180, 320)
    pts_blade = [(90, 26), (112, 68), (108, 214), (72, 214), (68, 68)]
    d.polygon(pts_blade, fill=fill_c, outline=line_c)
    d.line(pts_blade + [pts_blade[0]], fill=line_c, width=6, joint="curve")
    d.line([(90, 56), (90, 206)], fill=line_c, width=4)
    # 护手 + 剑柄
    d.rounded_rectangle([46, 210, 134, 232], radius=8, fill=fill_c, outline=line_c, width=6)
    d.rounded_rectangle([78, 232, 102, 282], radius=5, fill=fill_c, outline=line_c, width=6)
    d.ellipse([72, 276, 108, 304], fill=fill_c, outline=line_c, width=6)
    finish(im, "0", (90, 160))

    # 1. 冠笠 / 头盔
    im, d = canvas()
    d.chord([44, 68, 212, 208], 180, 360, fill=fill_c, outline=line_c, width=7)
    d.polygon([(26, 142), (128, 86), (230, 142), (196, 158), (60, 158)], fill=fill_c, outline=line_c)
    d.line([(26, 142), (128, 86), (230, 142), (196, 158), (60, 158), (26, 142)], fill=line_c, width=7, joint="curve")
    d.rounded_rectangle([94, 156, 162, 196], radius=10, fill=fill_c, outline=line_c, width=6)
    finish(im, "1")

    # 2. 武服 / 胸甲
    im, d = canvas()
    pts = [(68, 48), (104, 56), (128, 82), (152, 56), (188, 48), (214, 96), (186, 114),
           (178, 204), (78, 204), (70, 114), (42, 96)]
    d.polygon(pts, fill=fill_c, outline=line_c)
    d.line(pts + [pts[0]], fill=line_c, width=7, joint="curve")
    d.line([(96, 62), (156, 154)], fill=line_c, width=6)
    d.line([(74, 154), (182, 154)], fill=line_c, width=7)
    finish(im, "2")

    # 3. 护肩
    im, d = canvas()
    d.chord([36, 74, 152, 194], 160, 340, fill=fill_c, outline=line_c, width=7)
    d.chord([104, 74, 220, 194], 200, 380, fill=fill_c, outline=line_c, width=7)
    d.arc([48, 108, 144, 186], 180, 340, fill=line_c, width=6)
    d.arc([112, 108, 208, 186], 200, 360, fill=line_c, width=6)
    d.ellipse([110, 104, 146, 140], fill=fill_c, outline=line_c, width=6)
    finish(im, "3")

    # 4. 护臂 / 护手
    im, d = canvas()
    pts = [(84, 52), (176, 52), (192, 118), (174, 198), (82, 198), (64, 118)]
    d.polygon(pts, fill=fill_c, outline=line_c)
    d.line(pts + [pts[0]], fill=line_c, width=7, joint="curve")
    d.line([(72, 116), (186, 116)], fill=line_c, width=6)
    d.line([(76, 156), (180, 156)], fill=line_c, width=6)
    finish(im, "4")

    # 5. 快靴
    im, d = canvas()
    pts = [(82, 46), (154, 46), (156, 144), (210, 166), (212, 204), (66, 204), (72, 140)]
    d.polygon(pts, fill=fill_c, outline=line_c)
    d.line(pts + [pts[0]], fill=line_c, width=7, joint="curve")
    d.line([(80, 96), (154, 96)], fill=line_c, width=6)
    d.line([(68, 186), (210, 186)], fill=line_c, width=5)
    finish(im, "5")

    # 6. 剑翼（华丽双展翅剪影，仿 ref_00_03_00.png 右下大展翅！）
    im, d = canvas()
    for sx in (-1, 1):
        def P(x, y):
            return (128 + sx * x, y)
        wing = [P(10, 148), P(36, 98), P(108, 56), P(92, 104), P(106, 118), P(82, 142), P(94, 158), P(58, 186), P(18, 170)]
        d.polygon(wing, fill=fill_c, outline=line_c)
        d.line(wing + [wing[0]], fill=line_c, width=6, joint="curve")
        d.line([P(24, 142), P(88, 96)], fill=line_c, width=5)
        d.line([P(24, 156), P(78, 136)], fill=line_c, width=5)
    finish(im, "6")

    # 7. 腰带
    im, d = canvas()
    d.rounded_rectangle([32, 92, 224, 164], radius=24, fill=fill_c, outline=line_c, width=7)
    d.rounded_rectangle([94, 82, 162, 174], radius=12, fill=fill_c, outline=line_c, width=7)
    d.ellipse([112, 112, 144, 144], outline=line_c, width=6)
    finish(im, "7")

    # 8. 玉佩 / 项链
    im, d = canvas()
    d.arc([58, 38, 198, 158], 195, 345, fill=line_c, width=7)
    d.line([(64, 108), (112, 146)], fill=line_c, width=6)
    d.line([(192, 108), (144, 146)], fill=line_c, width=6)
    pts = [(128, 128), (168, 170), (128, 220), (88, 170)]
    d.polygon(pts, fill=fill_c, outline=line_c)
    d.line(pts + [pts[0]], fill=line_c, width=7, joint="curve")
    d.ellipse([114, 158, 142, 186], outline=line_c, width=5)
    finish(im, "8")

    # 9. 扳指 / 戒环
    im, d = canvas()
    d.ellipse([52, 76, 204, 216], fill=fill_c, outline=line_c, width=8)
    d.ellipse([80, 104, 176, 188], fill=(0, 0, 0, 0), outline=line_c, width=7)
    pts = [(128, 42), (162, 74), (128, 102), (94, 74)]
    d.polygon(pts, fill=fill_c, outline=line_c)
    d.line(pts + [pts[0]], fill=line_c, width=7, joint="curve")
    finish(im, "9")

    # 10. 符箓 / 挂坠
    im, d = canvas()
    d.rounded_rectangle([74, 48, 182, 208], radius=10, fill=fill_c, outline=line_c, width=7)
    d.line([(96, 86), (160, 86)], fill=line_c, width=6)
    d.line([(128, 72), (128, 176)], fill=line_c, width=6)
    d.line([(96, 134), (160, 118)], fill=line_c, width=6)
    d.line([(98, 168), (158, 158)], fill=line_c, width=6)
    finish(im, "10")

    # 11. 道印 (wide 2x slot: 320x180 -> 160x90)
    im, d = canvas(360, 200)
    d.rounded_rectangle([84, 34, 276, 166], radius=18, fill=fill_c, outline=line_c, width=7)
    d.rounded_rectangle([114, 54, 246, 146], radius=10, outline=line_c, width=5)
    d.ellipse([148, 68, 212, 132], outline=line_c, width=6)
    d.line([(180, 68), (180, 132)], fill=line_c, width=5)
    d.line([(148, 100), (212, 100)], fill=line_c, width=5)
    finish(im, "11", (180, 100))


def remove_white_bg_flood(im_rgba, thresh=232, soft=24, punch_holes=False, strip_pale_glow=False):
    """
    仅从四条图像边缘泛洪去除纯白背景（保护闭合黑墨线内部的白色高光！），
    punch_holes=True 时自动识别较大纯白封闭镂空洞（如铜钱方孔、牌坊门洞、市场木框内洞）并抠透明，
    strip_pale_glow=True 时将紧贴背景的淡米黄光晕做柔和半透明衰减，消除生硬切边。
    """
    arr = np.asarray(im_rgba.convert("RGBA"), dtype=np.float32).copy()
    h, w, _ = arr.shape
    r, g, b = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2]
    sat = np.maximum(np.maximum(r, g), b) - np.minimum(np.minimum(r, g), b)
    lum = 0.299 * r + 0.587 * g + 0.114 * b
    if strip_pale_glow:
        # 胜利皇冠背景的浅米黄淡光线全部视为外背景清掉（正式游戏内叠丝滑 ui_rayburst.png！）
        is_bg = ((lum >= 210) & (sat <= 92) & (b >= 130)) | ((lum >= 232) & (sat <= 40))
    else:
        is_bg = (lum >= thresh) & (sat <= 28)

    visited = np.zeros((h, w), dtype=bool)
    q = deque()
    for x in range(w):
        if is_bg[0, x]:
            visited[0, x] = True
            q.append((0, x))
        if is_bg[h - 1, x]:
            visited[h - 1, x] = True
            q.append((h - 1, x))
    for y in range(h):
        if is_bg[y, 0] and not visited[y, 0]:
            visited[y, 0] = True
            q.append((y, 0))
        if is_bg[y, w - 1] and not visited[y, w - 1]:
            visited[y, w - 1] = True
            q.append((y, w - 1))

    while q:
        y, x = q.popleft()
        for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
            ny, nx = y + dy, x + dx
            if 0 <= ny < h and 0 <= nx < w and not visited[ny, nx] and is_bg[ny, nx]:
                visited[ny, nx] = True
                q.append((ny, nx))

    if punch_holes:
        # 找出较大面积(>180px)的内部纯白镂空（门洞、铜钱孔、摊位内空等）
        pure_white = (lum >= 244) & (sat <= 12) & (~visited)
        seen = np.zeros((h, w), dtype=bool)
        ys_w, xs_w = np.where(pure_white)
        for sy, sx in zip(ys_w.tolist(), xs_w.tolist()):
            if seen[sy, sx]:
                continue
            comp = []
            cq = deque([(sy, sx)])
            seen[sy, sx] = True
            while cq:
                cy, cx = cq.popleft()
                comp.append((cy, cx))
                for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
                    ny, nx = cy + dy, cx + dx
                    if 0 <= ny < h and 0 <= nx < w and not seen[ny, nx] and pure_white[ny, nx]:
                        seen[ny, nx] = True
                        cq.append((ny, nx))
            if len(comp) >= 180:
                for cy, cx in comp:
                    visited[cy, cx] = True

    # 软羽化紧邻背景的 1~2px 半白抗锯齿边，并压暗去白雾
    bg_mask = visited.astype(np.float32)
    dil = np.asarray(Image.fromarray((bg_mask * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(5)), dtype=np.float32) / 255.0
    fringe = (dil > 0.5) & (~visited) & (lum > (thresh - soft)) & (sat <= (72 if strip_pale_glow else 42))

    arr[visited, 3] = 0.0
    if np.any(fringe):
        f_alpha = np.clip((thresh - lum[fringe]) / float(soft), 0.0, 1.0)
        arr[fringe, 3] = arr[fringe, 3] * f_alpha
        arr[fringe, :3] *= (0.45 + 0.55 * f_alpha[:, None])

    return Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGBA")


def crop_and_fit(im_rgba, out_size=(256, 256), pad_ratio=0.06):
    """按非透明包围盒居中缩放至统一标准画布。"""
    arr = np.asarray(im_rgba)
    ys, xs = np.where(arr[:, :, 3] > 24)
    if len(xs) == 0:
        return im_rgba.resize(out_size, Image.LANCZOS)
    x0, x1 = int(xs.min()), int(xs.max()) + 1
    y0, y1 = int(ys.min()), int(ys.max()) + 1
    cropped = im_rgba.crop((x0, y0, x1, y1))

    tw, th = out_size
    inner_w = int(tw * (1.0 - pad_ratio * 2))
    inner_h = int(th * (1.0 - pad_ratio * 2))
    cw, ch = cropped.size
    sc = min(inner_w / max(1, cw), inner_h / max(1, ch))
    nw, nh = max(1, int(round(cw * sc))), max(1, int(round(ch * sc)))
    resized = cropped.resize((nw, nh), Image.LANCZOS)
    canvas = Image.new("RGBA", out_size, (0, 0, 0, 0))
    canvas.paste(resized, ((tw - nw) // 2, (th - nh) // 2), resized)
    return canvas


def slice_grid_sheet(sheet_path, cols, rows, names, out_dir, out_size=(256, 256), thresh=232, punch_holes=False):
    """将 AI 生成的等分白底图标表切片、抠图、居中输出。"""
    if not sheet_path.exists():
        print(f"[WARN] Missing sheet: {sheet_path}")
        return
    im = Image.open(sheet_path).convert("RGBA")
    w, h = im.size
    cw, ch = w / cols, h / rows
    idx = 0
    for r in range(rows):
        for c in range(cols):
            if idx >= len(names):
                break
            cell = im.crop((int(c * cw), int(r * ch), int((c + 1) * cw), int((r + 1) * ch)))
            nobg = remove_white_bg_flood(cell, thresh=thresh, punch_holes=punch_holes)
            fitted = crop_and_fit(nobg, out_size=out_size, pad_ratio=0.05)
            dst = out_dir / names[idx]
            dst.parent.mkdir(parents=True, exist_ok=True)
            fitted.save(dst)
            print(f"[OK] Sliced -> {dst}")
            idx += 1


def process_single_icon(src_path, dst_path, out_size=(256, 256), pad_ratio=0.05, thresh=232, punch_holes=False, strip_pale_glow=False):
    if not src_path.exists():
        print(f"[WARN] Missing single icon: {src_path}")
        return
    im = Image.open(src_path).convert("RGBA")
    nobg = remove_white_bg_flood(im, thresh=thresh, punch_holes=punch_holes, strip_pale_glow=strip_pale_glow)
    fitted = crop_and_fit(nobg, out_size=out_size, pad_ratio=pad_ratio)
    dst_path.parent.mkdir(parents=True, exist_ok=True)
    fitted.save(dst_path)
    print(f"[OK] Processed -> {dst_path}")


def build_all(raw_dir=None):
    UI_OUT.mkdir(parents=True, exist_ok=True)
    ICON_OUT.mkdir(parents=True, exist_ok=True)

    # 1. 9-Slice 手绘羊皮纸与弹窗皮肤
    save_rgba(make_parchment_panel(256, 256, pad=10, radius=10, border_w=4.5, base_hex="F2E8D2", edge_hex="CBB792", notches=True, seed=11),
              UI_OUT / "ui_parchment_panel.png")
    save_rgba(make_parchment_panel(256, 256, pad=8, radius=10, border_w=3.2, base_hex="E5D8BC", edge_hex="C6B38E", notches=False, seed=12),
              UI_OUT / "ui_parchment_card.png")
    save_rgba(make_wood_header(256, 84), UI_OUT / "ui_wood_header.png")

    # 2. 手绘漫画切痕按钮（金 / 玉 / 朱 / 石）
    save_rgba(make_comic_button(256, 112, "FFE14A", "E59D18", "FFF8B0", "9C620A", seed=21), UI_OUT / "ui_btn_gold.png")
    save_rgba(make_comic_button(256, 112, "44B688", "288262", "8CE8BE", "1A5440", seed=22), UI_OUT / "ui_btn_jade.png")
    save_rgba(make_comic_button(256, 112, "DF4A3F", "A62320", "FF9A8A", "691210", seed=23), UI_OUT / "ui_btn_crimson.png")
    save_rgba(make_comic_button(256, 112, "9B8F7E", "6E6356", "C8BEA8", "463E35", seed=24), UI_OUT / "ui_btn_stone.png")

    # 3. 建筑分隔条与质感背景带
    save_rgba(make_stone_trim(512, 28), UI_OUT / "ui_stone_trim.png")
    save_rgba(make_textured_band(512, 160, "A88B65", "8B6F4E", seed=41, top_line=True, bot_line=True, vignette=0.22),
              UI_OUT / "ui_skill_belt_bg.png")
    save_rgba(make_textured_band(512, 360, "EFE5CE", "E0D2B4", seed=42, top_line=False, bot_line=False, vignette=0.12),
              UI_OUT / "ui_parchment_gear_bg.png")
    save_rgba(make_textured_band(512, 160, "3E3024", "241B14", seed=43, top_line=True, bot_line=False, vignette=0.26),
              UI_OUT / "ui_dock_bg.png")
    save_rgba(make_textured_band(512, 112, "DFD2B6", "CDBB98", seed=44, top_line=False, bot_line=False, vignette=0.14),
              UI_OUT / "ui_quest_strip_bg.png")

    # 4. 装备槽皮肤 + 12 剪影 + 技能圆章座 + 头像框 + 关闭印章
    save_rgba(make_slot_empty(160, 160), UI_OUT / "ui_slot_empty.png")
    save_rgba(make_slot_equipped_base(160, 160), UI_OUT / "ui_slot_equipped.png")
    save_rgba(make_slot_frame_overlay(160, 160), UI_OUT / "ui_slot_frame.png")
    save_rgba(make_skill_socket(192), UI_OUT / "ui_skill_socket.png")
    save_rgba(make_avatar_frame(192), UI_OUT / "ui_avatar_frame.png")
    save_rgba(make_close_x(96), UI_OUT / "ui_close_x.png")
    make_slot_silhouettes()

    # 5. 条框 / 刷墨带 / 任务带 / 心法树资产 / 控件
    save_rgba(make_bar_frame(256, 48), UI_OUT / "ui_bar_frame.png")
    save_rgba(make_bar_fill_gloss(128, 36), UI_OUT / "ui_bar_fill.png")
    save_rgba(make_brush_ribbon(256, 52, "1B1410", 0.80), UI_OUT / "ui_res_ribbon.png")
    save_rgba(make_brush_ribbon(320, 64, "BA2424", 0.88), UI_OUT / "ui_power_streak.png")
    save_rgba(make_quest_ribbon(420, 86, "D8CAAE", "B8A582", ready=False), UI_OUT / "ui_quest_ribbon.png")
    save_rgba(make_quest_ribbon(420, 86, "E8D38A", "C89F38", ready=True), UI_OUT / "ui_quest_ribbon_ready.png")
    save_rgba(make_talent_bg(540, 420), UI_OUT / "ui_talent_bg.png")
    save_rgba(make_hex_node(128, False), UI_OUT / "ui_talent_hex_off.png")
    save_rgba(make_hex_node(128, True), UI_OUT / "ui_talent_hex_on.png")
    save_rgba(make_hex_tab(210, 70, False), UI_OUT / "ui_tab_hex_off.png")
    save_rgba(make_hex_tab(210, 70, True), UI_OUT / "ui_tab_hex_on.png")
    make_toggle_assets()

    # 6. 处理 AI 生成的 bespoke 图标（若已就绪）
    if raw_dir is not None:
        rd = Path(raw_dir)
        process_single_icon(rd / "skill_shield.png", ICON_OUT / "skill_shield.png", (256, 256), 0.03)
        process_single_icon(rd / "skill_swordrain.png", ICON_OUT / "skill_rain.png", (256, 256), 0.03)
        process_single_icon(rd / "ui_furnace_pedestal.png", UI_OUT / "ui_furnace_pedestal.png", (384, 384), 0.03)
        process_single_icon(rd / "ui_victory_crest.png", UI_OUT / "ui_victory_crest.png", (640, 320), 0.04, thresh=205, punch_holes=True, strip_pale_glow=True)

        slice_grid_sheet(rd / "sheet_nav_6.png", 3, 2,
                         ["nav_sect.png", "nav_spirit.png", "nav_martial.png",
                          "nav_dungeon.png", "nav_realm.png", "nav_shop.png"],
                         UI_OUT, (256, 256), punch_holes=True)
        slice_grid_sheet(rd / "sheet_currency_6.png", 3, 2,
                         ["ic_jade.png", "ic_gold.png", "ic_dust.png",
                          "ic_soul.png", "ic_scroll.png", "ic_power_swords.png"],
                         UI_OUT, (256, 256), punch_holes=True)
        slice_grid_sheet(rd / "sheet_crests_4.png", 2, 2,
                         ["badge_auto.png", "badge_realm.png", "badge_boss.png", "ic_hourglass.png"],
                         UI_OUT, (256, 256), punch_holes=True)
        slice_grid_sheet(rd / "sheet_spirits_a.png", 2, 2,
                         ["spirit_0.png", "spirit_1.png", "spirit_2.png", "spirit_3.png"],
                         UI_OUT, (256, 256), punch_holes=True)
        slice_grid_sheet(rd / "sheet_spirits_b.png", 2, 2,
                         ["spirit_4.png", "spirit_5.png", "spirit_6.png", "spirit_7.png"],
                         UI_OUT, (256, 256), punch_holes=True)

    print(f"[DONE] UI kit built in {UI_OUT}")


if __name__ == "__main__":
    import sys
    raw = sys.argv[1] if len(sys.argv) > 1 else None
    build_all(raw)
