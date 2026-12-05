#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
ShadowForge (code_4) 商业级 UI 美术精修与图标切割管线（v3 顶级品质升级版）：
1. 导入 6 张全新 AI 手绘水墨殿堂/祭坛/溶洞/莲台/仙盟/血月原画（彻底淘汰平涂几何台！）；
2. 精确切割 3×3 核心图标集（魂晶漩涡球、石金龙云底座、世界之树徽章、演武场纹章、仙盟旗门、珍宝宝箱、3系水晶）与 4×4 武学/经脉图标集（16枚全手绘粗墨图标！），执行四边泛洪去白底 + 去白边光晕 + 居中留白裁切；
3. 重绘高透发光水彩品质装备格（ui_slot_equipped）、立体雕纹青铜/鎏金六角天赋框（ui_talent_hex_off/on）、高质感六角子页签（ui_tab_hex_off/on）、江湖传音气泡章（ui_chat_btn）、以及重做灵尘矿脉横幅（dg_banner_0）！
"""
import math
from collections import deque
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageEnhance, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / "Assets" / "Resources" / "Art"
UI_OUT = ART / "UI"
ICON_OUT = ART / "Icons"
BRAIN = Path("/Users/huyi/.gemini/antigravity/brain/da1c3b45-dad2-48f1-abb6-fceb2d0a70a1")
PREVIEW_DIR = BRAIN / "scratch" / "ui_art_preview"

INK = (26, 18, 13, 255)


def cover_resize(im, tw, th, anchor_y=0.5):
    im = im.convert("RGBA")
    w, h = im.size
    sc = max(tw / w, th / h)
    nw, nh = int(round(w * sc)), int(round(h * sc))
    r = im.resize((nw, nh), Image.LANCZOS)
    x0 = (nw - tw) // 2
    y0 = int(round((nh - th) * anchor_y))
    return r.crop((x0, y0, x0 + tw, y0 + th))


def add_frame_vignette(im, border=6, inner_gold=True, dark_edge=0.20, bottom_fade=0.0):
    arr = np.asarray(im.convert("RGBA"), dtype=np.float32)
    h, w, _ = arr.shape
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    nx = (xx / max(1, w - 1)) * 2.0 - 1.0
    ny = (yy / max(1, h - 1)) * 2.0 - 1.0
    vig = np.clip((nx * nx * 0.50 + ny * ny * 0.55) - 0.38, 0.0, 1.0) * dark_edge
    arr[:, :, :3] *= (1.0 - vig[:, :, None])
    if bottom_fade > 0.0:
        bf = np.clip((yy / h - (1.0 - bottom_fade)) / bottom_fade, 0.0, 1.0)
        arr[:, :, :3] *= (1.0 - bf[:, :, None] * 0.58)
    out = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    if border > 0:
        d = ImageDraw.Draw(out)
        d.rectangle([0, 0, w - 1, h - 1], outline=INK, width=border)
        if inner_gold:
            d.rectangle([border, border, w - 1 - border, h - 1 - border], outline=(222, 184, 112, 195), width=2)
    return out


def remove_white_bg(im, thresh=234, punch_center_hole=False, clear_inner_white=False, erode_white_halo=False):
    """边缘泛洪去白底 + 可选清除封闭白洞/柔白光晕 + 柔和抗锯齿消白边。"""
    im = im.convert("RGBA")
    arr = np.asarray(im, dtype=np.float32)
    h, w, _ = arr.shape
    rgb = arr[:, :, :3]
    maxc = np.max(rgb, axis=2)
    minc = np.min(rgb, axis=2)
    sat = maxc - minc
    is_bg = (minc >= thresh - 16) & (maxc >= thresh) & (sat <= 26)
    if erode_white_halo:
        is_bg = is_bg | ((minc >= 208) & (maxc >= 224) & (sat <= 48))

    visited = np.zeros((h, w), dtype=bool)
    q = deque()
    for x in range(w):
        for y in (0, h - 1):
            if is_bg[y, x] and not visited[y, x]:
                visited[y, x] = True
                q.append((y, x))
    for y in range(h):
        for x in (0, w - 1):
            if is_bg[y, x] and not visited[y, x]:
                visited[y, x] = True
                q.append((y, x))

    if punch_center_hole:
        cy, cx = int(h * 0.52), int(w * 0.50)
        for dy in range(-14, 15):
            for dx in range(-14, 15):
                yy, xx = cy + dy, cx + dx
                if 0 <= yy < h and 0 <= xx < w and is_bg[yy, xx] and not visited[yy, xx]:
                    visited[yy, xx] = True
                    q.append((yy, xx))

    while q:
        y, x = q.popleft()
        for ny, nx in ((y - 1, x), (y + 1, x), (y, x - 1), (y, x + 1)):
            if 0 <= ny < h and 0 <= nx < w and not visited[ny, nx] and is_bg[ny, nx]:
                visited[ny, nx] = True
                q.append((ny, nx))

    if clear_inner_white:
        inner_w = (~visited) & (minc >= 242) & (sat <= 14)
        visited = visited | inner_w

    alpha = np.where(visited, 0.0, 255.0).astype(np.float32)

    pad_v = np.pad(visited, 1, mode="constant", constant_values=True)
    near_bg = pad_v[:-2, 1:-1] | pad_v[2:, 1:-1] | pad_v[1:-1, :-2] | pad_v[1:-1, 2:]
    fringe = (~visited) & near_bg & (minc > 188) & (sat < 48)
    alpha[fringe] *= np.clip((244.0 - maxc[fringe]) / 56.0, 0.0, 1.0)
    a_im = Image.fromarray(np.clip(alpha, 0, 255).astype(np.uint8))
    a_blur = np.asarray(a_im.filter(ImageFilter.GaussianBlur(radius=0.55)), dtype=np.float32)
    alpha = np.minimum(alpha, a_blur * 1.15)

    out = arr.copy()
    out[:, :, 3] = np.clip(alpha, 0, 255)
    return Image.fromarray(out.astype(np.uint8))


def trim_and_center(im, out_size=256, pad_ratio=0.07):
    arr = np.asarray(im.convert("RGBA"))
    ys, xs = np.where(arr[:, :, 3] > 18)
    if len(xs) == 0:
        return Image.new("RGBA", (out_size, out_size), (0, 0, 0, 0))
    x0, y0, x1, y1 = int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1
    cropped = im.crop((x0, y0, x1, y1))
    cw, ch = cropped.size
    inner = int(round(out_size * (1.0 - pad_ratio * 2.0)))
    sc = min(inner / max(1, cw), inner / max(1, ch))
    nw, nh = max(1, int(round(cw * sc))), max(1, int(round(ch * sc)))
    rz = cropped.resize((nw, nh), Image.LANCZOS)
    canvas = Image.new("RGBA", (out_size, out_size), (0, 0, 0, 0))
    canvas.paste(rz, ((out_size - nw) // 2, (out_size - nh) // 2), rz)
    return canvas


def tint_crystal(im, hue_rgb_mult, sat=1.18, bright=1.02):
    im = im.convert("RGBA")
    im = ImageEnhance.Color(im).enhance(sat)
    im = ImageEnhance.Brightness(im).enhance(bright)
    arr = np.asarray(im, dtype=np.float32)
    # 按像素亮度重映射成翠绿 / 鎏金琥珀等高饱和晶体，同时完整保留黑墨线与纯白高光！
    a = arr[:, :, 3]
    lum = (arr[:, :, 0] * 0.299 + arr[:, :, 1] * 0.587 + arr[:, :, 2] * 0.114) / 255.0
    is_hi = np.clip((lum - 0.78) / 0.20, 0.0, 1.0)
    is_ink = np.clip((0.18 - lum) / 0.14, 0.0, 1.0)
    for c in range(3):
        colored = np.clip(lum * 255.0 * hue_rgb_mult[c], 0, 255)
        arr[:, :, c] = arr[:, :, c] * is_ink + (colored * (1.0 - is_hi) + 255.0 * is_hi) * (1.0 - is_ink)
    arr[:, :, 3] = a
    return Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))


def process_backgrounds():
    bgs = [
        ("ui_talent_bg_1796408540560.jpg", "ui_talent_bg.png", (1080, 1760), 0.50, 0, False, 0.10, 0.0),
        ("ui_engraving_altar_bg_1796408539157.jpg", "ui_engraving_altar_bg.png", (1080, 1760), 0.48, 0, False, 0.14, 0.16),
        ("ui_cavern_bg_1796408539597.jpg", "ui_cavern_bg.png", (1080, 1760), 0.50, 0, False, 0.14, 0.18),
        ("ui_spirit_stage_bg_1796408575147.jpg", "ui_spirit_stage_bg.png", (1080, 580), 0.52, 6, True, 0.18, 0.18),
        ("ui_guild_bg_1796408577087.jpg", "ui_guild_bg.png", (1080, 1760), 0.45, 0, False, 0.18, 0.22),
        ("ui_boss_preview_bg_1796408574648.jpg", "ui_boss_preview_bg.png", (840, 500), 0.46, 6, True, 0.16, 0.12),
    ]
    for src_name, dst_name, (tw, th), ay, border, gold, vig, bfade in bgs:
        p = BRAIN / src_name
        if not p.exists():
            print("[WARN] Missing", p)
            continue
        im = cover_resize(Image.open(p), tw, th, anchor_y=ay)
        im = add_frame_vignette(im, border=border, inner_gold=gold, dark_edge=vig, bottom_fade=bfade)
        im.save(UI_OUT / dst_name)
        print(f"[OK] {dst_name} ({tw}x{th})")

    # 重建 dg_banner_0.png（用全新手绘溶洞原画替代旧版 MS-Paint 多边形水晶！）
    cav_p = BRAIN / "ui_cavern_bg_1796408539597.jpg"
    kn_p = ART / "Enemies" / "en_knight.png"
    if cav_p.exists() and kn_p.exists():
        cav = Image.open(cav_p).convert("RGBA")
        cw, ch = cav.size
        crop = cav.crop((0, int(ch * 0.28), cw, int(ch * 0.68)))
        b0 = cover_resize(crop, 960, 224, anchor_y=0.52)
        kn = Image.open(kn_p).convert("RGBA").resize((220, 220), Image.LANCZOS)
        b0.alpha_composite(kn, (210, 12))
        b0 = add_frame_vignette(b0, border=6, inner_gold=True, dark_edge=0.30)
        b0.save(UI_OUT / "dg_banner_0.png")
        print("[OK] dg_banner_0.png rebuilt with hand-painted crystals!")


def slice_grid(sheet_path, rows, cols, out_specs, thresh=232, preview_name=None):
    im = Image.open(sheet_path).convert("RGBA")
    W, H = im.size
    cw, ch = W / cols, H / rows
    tiles = []
    for r in range(rows):
        for c in range(cols):
            idx = r * cols + c
            if idx >= len(out_specs):
                break
            spec = out_specs[idx]
            # 略收缩 2% 边缘防邻居微尘进入
            mx, my = int(cw * 0.015), int(ch * 0.015)
            box = (int(c * cw) + mx, int(r * ch) + my, int((c + 1) * cw) - mx, int((r + 1) * ch) - my)
            cell = im.crop(box)
            punch = spec.get("punch_hole", False)
            inner_w = spec.get("clear_inner_white", False)
            erode_h = spec.get("erode_halo", False)
            clean = remove_white_bg(cell, thresh=thresh, punch_center_hole=punch, clear_inner_white=inner_w, erode_white_halo=erode_h)
            sz = spec.get("size", 256)
            pad = spec.get("pad", 0.06)
            final = trim_and_center(clean, out_size=sz, pad_ratio=pad)
            for out_path in spec["outputs"]:
                out_path.parent.mkdir(parents=True, exist_ok=True)
                final.save(out_path)
            tiles.append((spec["label"], final))
            print(f"[OK] sliced {spec['label']} -> {[p.name for p in spec['outputs']]}")

    if preview_name:
        PREVIEW_DIR.mkdir(parents=True, exist_ok=True)
        tw = 180
        pr = Image.new("RGBA", (tw * cols, tw * rows), (56, 48, 42, 255))
        pd = ImageDraw.Draw(pr)
        for idx, (lbl, t_im) in enumerate(tiles):
            rr, cc = divmod(idx, cols)
            rz = t_im.resize((tw - 18, tw - 28), Image.LANCZOS)
            pr.paste(rz, (cc * tw + 9, rr * tw + 22), rz)
            pd.text((cc * tw + 6, rr * tw + 4), lbl, fill=(255, 236, 130, 255))
        pr.save(PREVIEW_DIR / preview_name)


def process_icon_sheets():
    core_p = BRAIN / "sheet_core_icons_1796408542018.jpg"
    if core_p.exists():
        core_specs = [
            {"label": "pedestal", "size": 320, "pad": 0.03, "punch_hole": True,
             "outputs": [UI_OUT / "ui_furnace_pedestal.png"]},
            {"label": "soul_orb", "size": 256, "pad": 0.04, "erode_halo": True,
             "outputs": [UI_OUT / "ui_soul_crystal_orb.png", UI_OUT / "ic_soul.png", ICON_OUT / "ui_bagua_orb.png"]},
            {"label": "worldtree", "size": 256, "pad": 0.04,
             "outputs": [UI_OUT / "badge_worldtree.png"]},
            {"label": "arena", "size": 256, "pad": 0.04,
             "outputs": [UI_OUT / "badge_arena.png"]},
            {"label": "guild", "size": 256, "pad": 0.04, "clear_inner_white": True,
             "outputs": [UI_OUT / "nav_guild.png"]},
            {"label": "chest", "size": 256, "pad": 0.05,
             "outputs": [UI_OUT / "ic_chest_gold.png"]},
            {"label": "ruby_dust", "size": 256, "pad": 0.05,
             "outputs": [UI_OUT / "ic_dust.png", UI_OUT / "ic_crystal_4.png"]},
            {"label": "cyan_crys", "size": 256, "pad": 0.05,
             "outputs": [UI_OUT / "ic_crystal_1.png"]},
            {"label": "myth_crys", "size": 256, "pad": 0.05,
             "outputs": [UI_OUT / "ic_crystal_5.png"]},
        ]
        slice_grid(core_p, 3, 3, core_specs, thresh=232, preview_name="core_icons_cut.png")

        # 顺手从高清手绘蓝晶派生 翠绿(2) 与 琥珀金(3) 水晶簇，5 品阶全部达到顶级手绘质感！
        c1 = Image.open(UI_OUT / "ic_crystal_1.png").convert("RGBA")
        tint_crystal(c1, (0.45, 1.32, 0.62), sat=1.18).save(UI_OUT / "ic_crystal_2.png")
        tint_crystal(c1, (1.42, 0.96, 0.28), sat=1.22).save(UI_OUT / "ic_crystal_3.png")
        print("[OK] ic_crystal_2.png & ic_crystal_3.png tinted cleanly")

    martial_p = BRAIN / "sheet_martial_icons_1796408582701.jpg"
    if martial_p.exists():
        # 16 枚武学天赋 & 8 维经脉手绘粗墨图标
        stat_map = {
            0: UI_OUT / "ic_stat_0.png",  # 攻击
            3: UI_OUT / "ic_stat_1.png",  # 防御
            4: UI_OUT / "ic_stat_2.png",  # 生命
            2: UI_OUT / "ic_stat_3.png",  # 暴击
            14: UI_OUT / "ic_stat_4.png", # 暴伤
            7: UI_OUT / "ic_stat_5.png",  # 吸血
            8: UI_OUT / "ic_stat_6.png",  # 攻速
            11: UI_OUT / "ic_stat_7.png", # 技伤
        }
        martial_specs = []
        for i in range(16):
            outs = [UI_OUT / f"talent_ic_{i}.png"]
            if i in stat_map:
                outs.append(stat_map[i])
            martial_specs.append({
                "label": f"t_{i}",
                "size": 192,
                "pad": 0.06,
                "clear_inner_white": i in (1, 5, 7, 11, 12),
                "erode_halo": i in (4, 7, 13),
                "outputs": outs
            })
        slice_grid(martial_p, 4, 4, martial_specs, thresh=232, preview_name="martial_icons_cut.png")


def upgrade_luminous_slot_and_hex_frames():
    """
    重绘商业顶级质感的关键 9-Slice/节点底板：
    1. ui_slot_equipped.png：对标《无尽宝藏》通透中心发光水彩品阶槽（明亮中心晕光 + 柔润边缘加深 + 精致内高光细框，绝不脏灰平涂！）；
    2. ui_talent_hex_off.png & ui_talent_hex_on.png：对标 frame_035.jpg 的立体倒角青铜/流金六角天赋底座（深暗内芯让手绘武学图标跳出来！）；
    3. ui_chat_btn.png：装备区左下角手绘粗墨江湖传音气泡小章；
    4. ui_round_badge_btn.png：武学殿右上角「总属性 / 流派预设」雕刻青铜圆形快捷章底。
    """
    # 1. 高透发光水彩品阶槽 (128x128, 9-slice border=22)
    sz = 128
    yy, xx = np.mgrid[0:sz, 0:sz].astype(np.float32)
    nx = (xx - (sz - 1) * 0.5) / ((sz - 1) * 0.5)
    ny = (yy - (sz - 1) * 0.5) / ((sz - 1) * 0.5)
    # 圆角矩形距离
    qx = np.abs(xx - (sz - 1) * 0.5) - (sz * 0.5 - 14.0)
    qy = np.abs(yy - (sz - 1) * 0.5) - (sz * 0.5 - 14.0)
    sdf = np.sqrt(np.maximum(qx, 0) ** 2 + np.maximum(qy, 0) ** 2) + np.minimum(np.maximum(qx, qy), 0) - 10.0
    alpha = np.clip((1.0 - sdf) * 2.2, 0.0, 1.0)

    r_rad = np.sqrt(nx * nx * 0.85 + ny * ny * 0.85)
    # 中心亮白通透（让染色后呈现出清透水彩发光感！）+ 边缘自然饱和压深
    center_glow = np.clip(1.0 - r_rad * 0.88, 0.0, 1.0) ** 1.35
    top_sheen = np.clip((1.0 - ny) * 0.5, 0.0, 1.0) * 0.14
    base_val = 0.72 + center_glow * 0.34 + top_sheen
    # 精致内嵌亮白细描边（距外框 7~10px）
    inner_rim = np.clip(1.0 - np.abs(sdf + 8.5) / 1.8, 0.0, 1.0) * 0.35
    val = np.clip(base_val + inner_rim, 0.0, 1.0)
    slot_arr = np.zeros((sz, sz, 4), dtype=np.uint8)
    slot_arr[:, :, 0] = (val * 255).astype(np.uint8)
    slot_arr[:, :, 1] = (val * 255).astype(np.uint8)
    slot_arr[:, :, 2] = (val * 255).astype(np.uint8)
    slot_arr[:, :, 3] = (alpha * 255).astype(np.uint8)
    Image.fromarray(slot_arr).save(UI_OUT / "ui_slot_equipped.png")
    print("[OK] ui_slot_equipped.png upgraded to luminous watercolor bevel")

    # 2. 立体倒角青铜 / 流金六角天赋底座 (192x192) — 严格对标 frame_035.jpg！
    def make_hex_socket(lit):
        s = 192
        im = Image.new("RGBA", (s, s), (0, 0, 0, 0))
        cx, cy = s * 0.5, s * 0.5

        def hex_pts(rad):
            # 尖顶竖直六边形（完全对标 frame_035.jpg ！）
            return [(cx + math.cos(math.radians(a)) * rad, cy + math.sin(math.radians(a)) * rad)
                    for a in (-90, -30, 30, 90, 150, 210)]

        d = ImageDraw.Draw(im)
        # 最外层柔和阴影/金晕
        if lit:
            glow = Image.new("RGBA", (s, s), (0, 0, 0, 0))
            gd = ImageDraw.Draw(glow)
            gd.polygon(hex_pts(88), fill=(255, 206, 78, 125))
            glow = glow.filter(ImageFilter.GaussianBlur(radius=7))
            im = Image.alpha_composite(im, glow)
            d = ImageDraw.Draw(im)

        # 厚焦墨外框
        d.polygon(hex_pts(84), fill=(24, 17, 12, 255))
        # 立体金属倒角环
        outer_rim = (232, 186, 72, 255) if lit else (122, 108, 92, 255)
        inner_rim = (156, 108, 32, 255) if lit else (76, 66, 56, 255)
        d.polygon(hex_pts(77), fill=outer_rim)
        # 上半受光高光折面
        top_pts = hex_pts(77)
        d.polygon([top_pts[5], top_pts[0], top_pts[1], (cx, cy)], fill=(255, 228, 126, 255) if lit else (154, 138, 118, 255))
        d.polygon(hex_pts(68), fill=inner_rim)
        # 凹陷深墨内腔（让中央手绘武学图标极致清晰！）
        core_col = (58, 44, 30, 255) if lit else (42, 37, 34, 255)
        d.polygon(hex_pts(63), fill=core_col, outline=(22, 15, 11, 255), width=3)
        # 内腔中心微弱暖光
        if lit:
            ig = Image.new("RGBA", (s, s), (0, 0, 0, 0))
            igd = ImageDraw.Draw(ig)
            igd.ellipse([cx - 38, cy - 38, cx + 38, cy + 38], fill=(255, 204, 86, 68))
            ig = ig.filter(ImageFilter.GaussianBlur(radius=12))
            im = Image.alpha_composite(im, ig)
            d = ImageDraw.Draw(im)
        # 6 角青铜铆钉点缀
        for px, py in hex_pts(72.5):
            rc = (255, 240, 172, 255) if lit else (172, 158, 138, 255)
            d.ellipse([px - 3.5, py - 3.5, px + 3.5, py + 3.5], fill=rc, outline=(26, 18, 12, 255), width=1)
        return im

    make_hex_socket(False).save(UI_OUT / "ui_talent_hex_off.png")
    make_hex_socket(True).save(UI_OUT / "ui_talent_hex_on.png")
    print("[OK] ui_talent_hex_off/on.png upgraded to sculpted bronze/gold hex sockets")

    # 3. 江湖传音聊天小圆章 (96x96)
    ch = Image.new("RGBA", (96, 96), (0, 0, 0, 0))
    cd = ImageDraw.Draw(ch)
    cd.rounded_rectangle([10, 14, 86, 70], radius=16, fill=(238, 224, 194, 255), outline=INK, width=5)
    cd.polygon([(24, 67), (18, 84), (44, 67)], fill=(238, 224, 194, 255))
    cd.line([(24, 69), (18, 84), (44, 69)], fill=INK, width=5)
    for dx in (32, 48, 64):
        cd.ellipse([dx - 5, 37, dx + 5, 47], fill=(82, 62, 44, 255))
    ch.save(UI_OUT / "ui_chat_btn.png")

    # 4. 青铜雕刻圆形快捷功能钮底座 (128x128，对标 frame_035.jpg 右上「总属性」圆章！)
    rb = Image.new("RGBA", (128, 128), (0, 0, 0, 0))
    rd = ImageDraw.Draw(rb)
    rd.ellipse([6, 6, 122, 122], fill=INK)
    rd.ellipse([12, 12, 116, 116], fill=(214, 174, 84, 255))
    rd.ellipse([18, 18, 110, 110], fill=(48, 38, 28, 255), outline=INK, width=3)
    # 内画精致 3 条列表纹
    for k, yy_line in enumerate((44, 64, 84)):
        rd.ellipse([36, yy_line - 5, 46, yy_line + 5], fill=(246, 228, 172, 255))
        rd.rounded_rectangle([54, yy_line - 4, 92, yy_line + 4], radius=3, fill=(246, 228, 172, 255))
    rb.save(UI_OUT / "ui_round_stats_btn.png")

    # 5. 流派预设卷轴圆形章 (128x128)
    pb = Image.new("RGBA", (128, 128), (0, 0, 0, 0))
    pd = ImageDraw.Draw(pb)
    pd.ellipse([6, 6, 122, 122], fill=INK)
    pd.ellipse([12, 12, 116, 116], fill=(76, 178, 142, 255))
    pd.ellipse([18, 18, 110, 110], fill=(32, 54, 48, 255), outline=INK, width=3)
    # 交叉双剑简化精致纹
    pd.line([(40, 86), (86, 40)], fill=(255, 236, 160, 255), width=7)
    pd.line([(40, 40), (86, 86)], fill=(255, 236, 160, 255), width=7)
    pd.ellipse([54, 54, 74, 74], fill=(255, 214, 96, 255), outline=INK, width=3)
    pb.save(UI_OUT / "ui_round_preset_btn.png")

    # 6. 精致小巧「+」金色圆标 (48x48，放货币条右侧，对标无尽宝藏顶部货币加号！)
    pl = Image.new("RGBA", (48, 48), (0, 0, 0, 0))
    pld = ImageDraw.Draw(pl)
    pld.ellipse([4, 4, 44, 44], fill=INK)
    pld.ellipse([8, 8, 40, 40], fill=(246, 198, 54, 255))
    pld.rectangle([20, 13, 28, 35], fill=INK)
    pld.rectangle([13, 20, 35, 28], fill=INK)
    pl.save(UI_OUT / "ui_plus_badge.png")
    print("[OK] Extra UI ornaments saved!")


if __name__ == "__main__":
    process_backgrounds()
    process_icon_sheets()
    upgrade_luminous_slot_and_hex_frames()
