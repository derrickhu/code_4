#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
ShadowForge (code_4) 商业级 2D 怪物 Spine 式解剖分件切割与关节补全管线 (v2 零残影精修版)：
- 100% 彻底扣除已分出部件（零 8% 幽灵叠影）；
- 精确避让武器/弓弦/狼牙/牛鼻重叠区；
- 在隐藏关节旋转枢轴处以原画同色无黑圈柔帽衬底，任意 ±45° 迈腿挥砍严丝合缝！
"""
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
ENEMY_SRC = ROOT / "Assets" / "Resources" / "Art" / "Enemies"
PARTS_OUT = ENEMY_SRC / "Parts"
FX_OUT = ROOT / "Assets" / "Resources" / "Art" / "Fx"
SCRATCH_PREVIEW = Path("/Users/huyi/.gemini/antigravity/brain/da1c3b45-dad2-48f1-abb6-fceb2d0a70a1/scratch/enemy_parts_preview")

PPU = 256.0


def poly_mask(size, pts, feather=1.4):
    w, h = size
    m = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(m)
    d.polygon(pts, fill=255)
    if feather > 0:
        m = m.filter(ImageFilter.GaussianBlur(radius=feather))
    return np.asarray(m, dtype=np.float32) / 255.0


def circle_mask(size, cx, cy, r, feather=2.0):
    w, h = size
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    dist = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2)
    return np.clip((r - dist) / max(0.5, feather) + 0.5, 0.0, 1.0)


def sample_median_color(arr, cx, cy, r=14):
    h, w, _ = arr.shape
    x0, x1 = max(0, int(cx - r)), min(w, int(cx + r))
    y0, y1 = max(0, int(cy - r)), min(h, int(cy + r))
    patch = arr[y0:y1, x0:x1]
    vis = patch[patch[:, :, 3] > 180]
    if len(vis) < 10:
        return np.array([75, 65, 58], dtype=np.float32)
    luma = vis[:, 0] * 0.3 + vis[:, 1] * 0.59 + vis[:, 2] * 0.11
    mid = vis[luma > 34]
    if len(mid) < 6:
        mid = vis
    return np.median(mid[:, :3], axis=0).astype(np.float32)


def paint_joint_cap(part_arr, cx, cy, rx, ry, fill_rgb, outline_strength=0.35):
    """在关节旋转枢轴周围补涂平滑圆润的水墨肩帽/髋帽（仅填透明空洞，绝不破坏手绘线条，且弱化内侧黑圈）。"""
    h, w, _ = part_arr.shape
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    nx = (xx - cx) / max(1.0, rx)
    ny = (yy - cy) / max(1.0, ry)
    r = np.sqrt(nx * nx + ny * ny)
    inside = np.clip((1.0 - r) * 5.0, 0.0, 1.0)
    if np.max(inside) <= 0.01:
        return part_arr

    out = part_arr.copy()
    orig_a = out[:, :, 3] / 255.0

    edge = np.clip((r - 0.80) * 5.0, 0.0, 1.0) * inside
    shade = np.clip(0.90 - nx * 0.12 - ny * 0.14, 0.65, 1.06)
    cap_rgb = np.clip(fill_rgb[None, None, :] * shade[:, :, None], 0, 255)
    ink = np.array([26.0, 20.0, 18.0], dtype=np.float32)
    cap_rgb = cap_rgb * (1.0 - edge[:, :, None] * outline_strength) + ink[None, None, :] * (edge[:, :, None] * outline_strength)

    new_a = orig_a + inside * (1.0 - orig_a)
    safe_a = np.maximum(new_a, 1e-5)
    for c in range(3):
        out[:, :, c] = (out[:, :, c] * orig_a + cap_rgb[:, :, c] * inside * (1.0 - orig_a)) / safe_a
    out[:, :, 3] = np.clip(new_a * 255.0, 0, 255)
    return out


def extract_part(src_arr, mask, pivot_xy, joint_caps=None, pad=8):
    h, w, _ = src_arr.shape
    part = src_arr.copy().astype(np.float32)
    # 硬净化极低半透残留（< 0.06 直接清零，彻底消灭任何幽灵淡影！）
    clean_m = np.where(mask < 0.06, 0.0, np.clip(mask, 0.0, 1.0))
    part[:, :, 3] = part[:, :, 3] * clean_m

    if joint_caps:
        for (cx, cy, rx, ry, col_rgb, ol) in joint_caps:
            part = paint_joint_cap(part, cx, cy, rx, ry, col_rgb, ol)

    alpha = part[:, :, 3]
    ys, xs = np.where(alpha > 14)
    px, py = pivot_xy
    if len(xs) == 0:
        x0, y0, x1, y1 = max(0, int(px - 16)), max(0, int(py - 16)), min(w, int(px + 16)), min(h, int(py + 16))
    else:
        x0 = max(0, min(int(xs.min()), int(px) - 4) - pad)
        y0 = max(0, min(int(ys.min()), int(py) - 4) - pad)
        x1 = min(w, max(int(xs.max()) + 1, int(px) + 5) + pad)
        y1 = min(h, max(int(ys.max()) + 1, int(py) + 5) + pad)

    crop = part[y0:y1, x0:x1]
    cw, ch = x1 - x0, y1 - y0
    norm_px = (px - x0) / float(cw)
    norm_py = 1.0 - (py - y0) / float(ch)
    img = Image.fromarray(np.clip(crop, 0, 255).astype(np.uint8))
    return img, (round(norm_px, 4), round(norm_py, 4))


def scale_pts(pts, s):
    return [(x * s, y * s) for (x, y) in pts]


def build_enemy_specs():
    return {
        # 1. 朽木矿工
        "en_goblin": {
            "ground_y": 466.0,
            "torso_pivot": (256.0, 336.0),
            "parts": {
                "head": {
                    "pivot": (244.0, 226.0),
                    "poly": [(132, 16), (416, 16), (416, 198), (336, 224), (274, 248), (188, 242), (144, 195)],
                    "cap": (244, 226, 20, 14),
                    "sample": (244, 200),
                },
                "arm_front": {
                    "pivot": (204.0, 256.0),
                    "poly": [(14, 286), (138, 286), (176, 232), (218, 238), (212, 304), (206, 338), (144, 378), (14, 388)],
                    "cap": (204, 256, 18, 16),
                    "sample": (196, 266),
                },
                "arm_back": {
                    "pivot": (314.0, 246.0),
                    "poly": [(298, 226), (374, 226), (468, 308), (454, 412), (350, 392), (312, 332)],
                    "cap": (314, 246, 18, 16),
                    "sample": (324, 260),
                },
                "leg_front": {
                    "pivot": (214.0, 362.0),
                    # 左侧严格避开狼牙棒与蓝手指
                    "poly": [(158, 384), (186, 356), (242, 356), (246, 404), (226, 488), (112, 488), (116, 428)],
                    "cap": (214, 362, 22, 18),
                    "sample": (198, 392),
                },
                "leg_back": {
                    "pivot": (298.0, 362.0),
                    "poly": [(276, 356), (344, 356), (418, 416), (418, 488), (320, 488), (288, 418)],
                    "cap": (298, 362, 22, 18),
                    "sample": (328, 392),
                },
            },
            "torso_poly": [(186, 212), (328, 212), (348, 332), (344, 408), (244, 414), (180, 378), (184, 268)],
            "torso_caps": [(206, 258, 20, 18), (312, 248, 20, 18), (256, 356, 48, 22)],
            "torso_sub_full": ["head", "arm_back", "leg_front", "leg_back"],
            "torso_sub_dist": [("arm_front", 22.0)],
        },

        # 2. 狂啸影狼
        "en_wolf": {
            "ground_y": 466.0,
            "torso_pivot": (244.0, 326.0),
            "parts": {
                "head": {
                    "pivot": (192.0, 202.0),
                    "poly": [(46, 86), (228, 80), (246, 178), (218, 248), (144, 276), (52, 268)],
                    "cap": (192, 202, 26, 22),
                    "sample": (182, 186),
                },
                "arm_front": {
                    "pivot": (146.0, 266.0),
                    # 严格从狼颚下方切出前爪，绝不蹭到牙齿和前膝盖！
                    "poly": [(12, 294), (104, 268), (156, 252), (186, 258), (178, 292), (132, 344), (104, 386), (14, 386)],
                    "sub_parts": ["head"],
                    "cap": (146, 266, 16, 15),
                    "sample": (122, 298),
                },
                "arm_back": {
                    "pivot": (306.0, 228.0),
                    "poly": [(282, 198), (356, 202), (362, 316), (340, 376), (274, 372), (276, 286)],
                    "cap": (306, 228, 20, 18),
                    "sample": (316, 280),
                },
                "tail": {
                    "pivot": (338.0, 346.0),
                    "poly": [(336, 308), (376, 166), (496, 136), (498, 356), (434, 412), (342, 396)],
                    "sub_parts": ["arm_back"],
                    "cap": (338, 346, 18, 18),
                    "sample": (404, 346),
                },
                "leg_front": {
                    "pivot": (200.0, 346.0),
                    "poly": [(86, 404), (144, 336), (222, 336), (226, 392), (192, 488), (86, 488)],
                    "sub_parts": ["arm_front"],
                    "cap": (200, 346, 24, 20),
                    "sample": (168, 376),
                },
                "leg_back": {
                    "pivot": (306.0, 366.0),
                    "poly": [(276, 364), (366, 364), (402, 420), (404, 488), (308, 488), (278, 412)],
                    "sub_parts": ["arm_back", "tail"],
                    "cap": (306, 366, 24, 20),
                    "sample": (334, 406),
                },
            },
            "torso_poly": [(154, 92), (318, 98), (344, 246), (332, 370), (266, 434), (176, 368), (156, 232)],
            "torso_caps": [(174, 250, 24, 20), (304, 232, 24, 20), (246, 352, 50, 26)],
            "torso_sub_full": ["head", "tail"],
            "torso_sub_dist": [("arm_front", 20.0), ("arm_back", 20.0), ("leg_front", 22.0), ("leg_back", 22.0)],
        },

        # 3. 沼泽骨弓
        "en_archer": {
            "ground_y": 468.0,
            "torso_pivot": (304.0, 336.0),
            "parts": {
                "head": {
                    "pivot": (288.0, 228.0),
                    "poly": [(166, 54), (446, 54), (446, 178), (362, 212), (334, 250), (248, 250), (230, 178), (166, 166)],
                    "cap": (288, 228, 18, 16),
                    "sample": (296, 198),
                },
                "arm_front": {
                    "pivot": (244.0, 244.0),
                    # 完整保留长弓 + 握弓臂 + 蓄势幽青魂箭（整体抬弓瞄准零断弓；射出瞬间由战场发射真飞行箭矢！）
                    "poly": [(12, 304), (104, 286), (104, 102), (218, 102), (212, 224), (266, 224), (268, 288), (222, 328), (252, 444), (234, 494), (108, 470), (104, 394), (12, 392)],
                    "sub_parts": ["head"],
                    "cap": (244, 244, 18, 16),
                    "sample": (244, 258),
                },
                "arm_back": {
                    "pivot": (368.0, 214.0),
                    "poly": [(318, 226), (366, 186), (484, 184), (484, 274), (392, 296), (318, 284)],
                    "cap": (368, 214, 18, 16),
                    "sample": (388, 218),
                },
                "leg_front": {
                    "pivot": (266.0, 356.0),
                    "poly": [(222, 344), (294, 344), (294, 412), (288, 488), (242, 488), (236, 410)],
                    "sub_parts": ["arm_front"],
                    "cap": (266, 356, 20, 18),
                    "sample": (258, 384),
                },
                "leg_back": {
                    "pivot": (356.0, 356.0),
                    "poly": [(332, 344), (416, 344), (466, 404), (470, 488), (382, 488), (344, 414)],
                    "cap": (356, 356, 20, 18),
                    "sample": (396, 390),
                },
            },
            "torso_poly": [(232, 200), (396, 200), (446, 306), (396, 434), (250, 434), (222, 326)],
            "torso_caps": [(244, 244, 20, 18), (368, 216, 20, 18), (304, 352, 48, 24)],
            "torso_sub_full": ["head", "arm_front"],
            "torso_sub_dist": [("arm_back", 20.0), ("leg_front", 20.0), ("leg_back", 20.0)],
        },

        # 4. 掘墓铁卫
        "en_knight": {
            "ground_y": 468.0,
            "torso_pivot": (292.0, 344.0),
            "parts": {
                "head": {
                    "pivot": (286.0, 232.0),
                    "poly": [(228, 110), (346, 110), (350, 226), (324, 250), (248, 250), (228, 226)],
                    "cap": (286, 232, 20, 16),
                    "sample": (286, 180),
                },
                "arm_front": {
                    "pivot": (220.0, 244.0),
                    # 精确勾勒左护肩 + 左臂 + 整根战戟，绝不切进胸腹腰带！
                    "poly": [
                        (4, 414), (144, 354), (176, 302), (172, 214), (236, 198), (244, 266),
                        (226, 314), (248, 336), (484, 260), (492, 286), (256, 368), (222, 392),
                        (142, 474), (8, 466)
                    ],
                    "cap": (220, 244, 22, 20),
                    "sample": (212, 248),
                },
                "arm_back": {
                    "pivot": (362.0, 232.0),
                    "poly": [(338, 186), (428, 204), (434, 336), (372, 352), (348, 286)],
                    "cap": (362, 232, 20, 18),
                    "sample": (378, 238),
                },
                "leg_front": {
                    "pivot": (244.0, 386.0),
                    # 严格位于战戟杆下方，绝不夹带戟柄！
                    "poly": [(166, 418), (220, 386), (272, 376), (264, 428), (232, 488), (156, 488)],
                    "sub_parts": ["arm_front"],
                    "cap": (244, 386, 22, 18),
                    "sample": (212, 418),
                },
                "leg_back": {
                    "pivot": (338.0, 376.0),
                    "poly": [(318, 362), (382, 362), (430, 416), (430, 488), (344, 488), (324, 416)],
                    "cap": (338, 376, 22, 18),
                    "sample": (368, 412),
                },
            },
            # 躯干保留完整铁甲胸腹与裙甲（仅扣除头与远端四肢，保留战戟后的胸腹实底！）
            "torso_poly": [(214, 214), (366, 214), (390, 376), (348, 428), (242, 428), (202, 372)],
            "torso_caps": [(222, 248, 22, 20), (362, 234, 22, 20), (292, 358, 52, 26)],
            "torso_sub_full": ["head", "leg_front", "leg_back"],
            "torso_sub_dist": [("arm_back", 22.0)],
        },

        # 5. 炎魔牛王 Boss（按 512 书写自动 ×1.25 到 640）
        "boss_treant": {
            "ground_y": 476.0,
            "torso_pivot": (272.0, 338.0),
            "parts": {
                "head": {
                    "pivot": (198.0, 198.0),
                    "poly": [(104, 60), (268, 56), (266, 174), (236, 236), (144, 248), (108, 180)],
                    "cap": (198, 198, 28, 22),
                    "sample": (190, 180),
                },
                "arm_front": {
                    "pivot": (144.0, 238.0),
                    "poly": [(6, 256), (62, 162), (168, 184), (186, 248), (132, 314), (126, 376), (10, 376)],
                    "sub_parts": ["head"],
                    "cap": (144, 238, 20, 18),
                    "sample": (134, 254),
                },
                "arm_back": {
                    "pivot": (364.0, 206.0),
                    "poly": [(344, 152), (498, 108), (506, 362), (416, 376), (382, 294), (336, 242)],
                    "cap": (364, 206, 28, 24),
                    "sample": (404, 248),
                },
                "leg_front": {
                    "pivot": (212.0, 356.0),
                    "poly": [(116, 362), (178, 336), (254, 344), (242, 418), (218, 494), (118, 494)],
                    "cap": (212, 356, 30, 24),
                    "sample": (176, 396),
                },
                "leg_back": {
                    "pivot": (346.0, 356.0),
                    "poly": [(314, 340), (414, 344), (452, 414), (456, 494), (366, 494), (318, 418)],
                    "cap": (346, 356, 30, 24),
                    "sample": (388, 396),
                },
            },
            "torso_poly": [(110, 12), (412, 12), (404, 260), (394, 386), (318, 444), (210, 444), (144, 362), (136, 198)],
            "torso_caps": [(164, 224, 32, 28), (364, 208, 32, 28), (274, 352, 68, 30)],
            "torso_sub_full": ["head", "leg_front", "leg_back"],
            "torso_sub_dist": [("arm_front", 28.0), ("arm_back", 28.0)],
        },
    }


def build_enemy_arrow_sprite():
    w, h = 256, 96
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    cy = h // 2
    ink = (22, 18, 16, 255)
    glow = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow)
    gd.ellipse([12, cy - 30, 118, cy + 30], fill=(42, 238, 205, 130))
    gd.ellipse([18, cy - 18, 92, cy + 18], fill=(175, 255, 240, 160))
    glow = glow.filter(ImageFilter.GaussianBlur(radius=6))
    im = Image.alpha_composite(im, glow)
    d = ImageDraw.Draw(im)

    d.polygon([(204, cy), (242, cy - 16), (228, cy), (242, cy + 16)], fill=(66, 178, 168, 255), outline=ink, width=4)
    d.rectangle([72, cy - 4, 216, cy + 4], fill=(92, 66, 46, 255), outline=ink, width=3)
    head_pts = [(16, cy), (76, cy - 22), (62, cy - 7), (96, cy - 14), (78, cy), (96, cy + 14), (62, cy + 7), (76, cy + 22)]
    d.polygon(head_pts, fill=(58, 235, 198, 255), outline=ink, width=4)
    inner_pts = [(28, cy), (66, cy - 11), (56, cy), (66, cy + 11)]
    d.polygon(inner_pts, fill=(215, 255, 246, 255))

    FX_OUT.mkdir(parents=True, exist_ok=True)
    im.save(FX_OUT / "fx_enemy_arrow.png")
    print("[OK] fx_enemy_arrow.png")


def process_all():
    PARTS_OUT.mkdir(parents=True, exist_ok=True)
    SCRATCH_PREVIEW.mkdir(parents=True, exist_ok=True)
    specs = build_enemy_specs()
    manifest = {}

    for enemy_key, spec in specs.items():
        src_path = ENEMY_SRC / f"{enemy_key}.png"
        im = Image.open(src_path).convert("RGBA")
        w, h = im.size
        s = w / 512.0
        arr = np.asarray(im, dtype=np.float32)

        ground_y = spec["ground_y"] * s
        torso_piv = (spec["torso_pivot"][0] * s, spec["torso_pivot"][1] * s)

        # 第一遍先算全部原始掩码
        raw_masks = {}
        for pname, pdef in spec["parts"].items():
            raw_masks[pname] = poly_mask((w, h), scale_pts(pdef["poly"], s), feather=1.3 * s)

        # 第二遍扣除重叠部件并保存
        limb_masks = {}
        part_meta = {}
        preview_tiles = []

        for pname, pdef in spec["parts"].items():
            m = raw_masks[pname].copy()
            for sub_p in pdef.get("sub_parts", []):
                if sub_p in raw_masks:
                    m = np.clip(m * (1.0 - raw_masks[sub_p]), 0.0, 1.0)
            limb_masks[pname] = m
            piv = (pdef["pivot"][0] * s, pdef["pivot"][1] * s)

            caps = []
            if pdef.get("cap") is not None:
                cx, cy, rx, ry = [v * s for v in pdef["cap"]]
                sx, sy = [v * s for v in pdef["sample"]]
                col = sample_median_color(arr, sx, sy, r=int(14 * s))
                caps.append((cx, cy, rx, ry, col, 0.25))

            crop_img, norm_piv = extract_part(arr, m, piv, caps, pad=int(8 * s))
            out_name = f"{enemy_key}_{pname}"
            crop_img.save(PARTS_OUT / f"{out_name}.png")

            off_x = round((piv[0] - w * 0.5) / PPU, 4)
            off_y = round((ground_y - piv[1]) / PPU, 4)
            part_meta[pname] = {
                "file": out_name,
                "pivot": norm_piv,
                "offset": [off_x, off_y],
            }
            preview_tiles.append((pname, crop_img))

        # 第三遍：纯净提取躯干层（100% 扣除头/远端肢体，零幽灵残影！）
        t_mask = poly_mask((w, h), scale_pts(spec["torso_poly"], s), feather=1.5 * s)
        for sub_k in spec.get("torso_sub_full", []):
            if sub_k in limb_masks:
                t_mask = np.clip(t_mask * (1.0 - limb_masks[sub_k]), 0.0, 1.0)
        for (sub_k, keep_r) in spec.get("torso_sub_dist", []):
            if sub_k in limb_masks:
                pdef = spec["parts"][sub_k]
                piv = (pdef["pivot"][0] * s, pdef["pivot"][1] * s)
                keep_joint = circle_mask((w, h), piv[0], piv[1], keep_r * s, feather=6.0 * s)
                cut_m = np.clip(limb_masks[sub_k] * (1.0 - keep_joint), 0.0, 1.0)
                t_mask = np.clip(t_mask * (1.0 - cut_m), 0.0, 1.0)

        t_caps = []
        for (cx, cy, rx, ry) in spec["torso_caps"]:
            cx, cy, rx, ry = cx * s, cy * s, rx * s, ry * s
            col = sample_median_color(arr, torso_piv[0], torso_piv[1] - 28 * s, r=int(24 * s))
            t_caps.append((cx, cy, rx, ry, col, 0.15))

        torso_img, torso_norm_piv = extract_part(arr, t_mask, torso_piv, t_caps, pad=int(8 * s))
        torso_name = f"{enemy_key}_torso"
        torso_img.save(PARTS_OUT / f"{torso_name}.png")
        part_meta["torso"] = {
            "file": torso_name,
            "pivot": torso_norm_piv,
            "offset": [round((torso_piv[0] - w * 0.5) / PPU, 4), round((ground_y - torso_piv[1]) / PPU, 4)],
        }
        preview_tiles.insert(0, ("torso", torso_img))

        manifest[enemy_key] = {
            "sourceSize": [w, h],
            "groundY": ground_y,
            "parts": part_meta,
        }

        tw, th = 220, 220
        sheet = Image.new("RGBA", (tw * len(preview_tiles), th), (46, 52, 58, 255))
        sd = ImageDraw.Draw(sheet)
        for idx, (pname, pimg) in enumerate(preview_tiles):
            sc = min((tw - 20) / max(1, pimg.width), (th - 36) / max(1, pimg.height))
            rz = pimg.resize((max(1, int(pimg.width * sc)), max(1, int(pimg.height * sc))), Image.LANCZOS)
            ox = idx * tw + (tw - rz.width) // 2
            oy = 24 + (th - 28 - rz.height) // 2
            sheet.paste(rz, (ox, oy), rz)
            sd.text((idx * tw + 8, 4), pname, fill=(255, 236, 120, 255))
        sheet.save(SCRATCH_PREVIEW / f"{enemy_key}_parts.png")
        print(f"[OK] {enemy_key}: {len(part_meta)} clean parts saved")

    write_cs_metadata(manifest)
    build_enemy_arrow_sprite()


def write_cs_metadata(manifest):
    lines = [
        "// Auto-generated by tools/enemy_rig_pipeline/cut_enemy_rigs.py",
        "using System.Collections.Generic;",
        "using UnityEngine;",
        "",
        "namespace ShadowForge",
        "{",
        "    public struct EnemyPartSpec",
        "    {",
        "        public string ArtKey;",
        "        public Vector2 Pivot;",
        "        public Vector2 RestOffset;",
        "    }",
        "",
        "    public static class EnemyRigCatalog",
        "    {",
        "        public static readonly Dictionary<string, Vector2> PartPivots = new Dictionary<string, Vector2>",
        "        {",
    ]
    for ek, ed in manifest.items():
        for pname, p in ed["parts"].items():
            fn = p["file"].lower()
            px, py = p["pivot"]
            lines.append(f'            {{ "{fn}", new Vector2({px:.4f}f, {py:.4f}f) }},')
    lines.append("        };")
    lines.append("")
    lines.append("        public static readonly Dictionary<string, Dictionary<string, EnemyPartSpec>> Rigs = new Dictionary<string, Dictionary<string, EnemyPartSpec>>")
    lines.append("        {")
    for ek, ed in manifest.items():
        lines.append(f'            {{ "{ek}", new Dictionary<string, EnemyPartSpec>')
        lines.append("            {")
        for pname, p in ed["parts"].items():
            px, py = p["pivot"]
            ox, oy = p["offset"]
            lines.append(
                f'                {{ "{pname}", new EnemyPartSpec {{ ArtKey = "Enemies/Parts/{p["file"]}", Pivot = new Vector2({px:.4f}f, {py:.4f}f), RestOffset = new Vector2({ox:.4f}f, {oy:.4f}f) }} }},'
            )
        lines.append("            } },")
    lines.append("        };")
    lines.append("    }")
    lines.append("}")

    out_cs = ROOT / "Assets" / "Scripts" / "Game" / "EnemyRigCatalog.cs"
    out_cs.write_text("\n".join(lines) + "\n", encoding="utf-8")
    print(f"[OK] Wrote {out_cs}")


if __name__ == "__main__":
    process_all()
