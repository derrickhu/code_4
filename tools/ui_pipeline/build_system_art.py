#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
ShadowForge (code_4) 深度商业系统高阶水墨 UI 资产管线：
结合 AI 手绘水墨原画（宗门庭院、坊市掌柜）与工程内真实雾山五行画风原画（山水、妖王、神兵、剑气），
产出商业顶级质量的系统级大场景图、4张宽幅秘境横幅卡、剑灵展示祭坛、刻印灵台、灵脉洞穴、5品阶灵晶与8维经脉图标。
"""
import math
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageEnhance, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / "Assets" / "Resources" / "Art"
UI_OUT = ART / "UI"
BRAIN = Path("/Users/huyi/.gemini/antigravity/brain/49171daa-521f-4ac9-a70f-8291ccae0326")

INK = (26, 18, 13, 255)


def hex_rgb(h):
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))


def cover_resize(im, tw, th, anchor_y=0.5):
    im = im.convert("RGBA")
    w, h = im.size
    sc = max(tw / w, th / h)
    nw, nh = int(round(w * sc)), int(round(h * sc))
    r = im.resize((nw, nh), Image.LANCZOS)
    x0 = (nw - tw) // 2
    y0 = int(round((nh - th) * anchor_y))
    return r.crop((x0, y0, x0 + tw, y0 + th))


def add_vignette_and_ink_frame(im, border=6, inner_gold=True, dark_edge=0.35, bottom_fade=0.0):
    arr = np.asarray(im.convert("RGBA"), dtype=np.float32)
    h, w, _ = arr.shape
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    nx = (xx / max(1, w - 1)) * 2.0 - 1.0
    ny = (yy / max(1, h - 1)) * 2.0 - 1.0
    vig = np.clip((nx * nx * 0.55 + ny * ny * 0.65) - 0.35, 0.0, 1.0) * dark_edge
    arr[:, :, :3] *= (1.0 - vig[:, :, None])
    if bottom_fade > 0.0:
        bf = np.clip((yy / h - (1.0 - bottom_fade)) / bottom_fade, 0.0, 1.0)
        arr[:, :, :3] *= (1.0 - bf[:, :, None] * 0.72)
    out = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGBA")
    if border > 0:
        d = ImageDraw.Draw(out)
        d.rectangle([0, 0, w - 1, h - 1], outline=INK, width=border)
        if inner_gold:
            d.rectangle([border, border, w - 1 - border, h - 1 - border], outline=(218, 182, 112, 185), width=2)
    return out


def grade_color(im, mult_rgb, sat=1.0, contrast=1.08, bright=1.0):
    im = im.convert("RGBA")
    if sat != 1.0:
        im = ImageEnhance.Color(im).enhance(sat)
    if contrast != 1.0:
        im = ImageEnhance.Contrast(im).enhance(contrast)
    if bright != 1.0:
        im = ImageEnhance.Brightness(im).enhance(bright)
    arr = np.asarray(im, dtype=np.float32)
    arr[:, :, 0] *= mult_rgb[0]
    arr[:, :, 1] *= mult_rgb[1]
    arr[:, :, 2] *= mult_rgb[2]
    return Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGBA")


def add_radial_glow(canvas, cx, cy, rx, ry, rgb, strength=0.65):
    w, h = canvas.size
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    dist = np.sqrt(((xx - cx) / max(1.0, rx)) ** 2 + ((yy - cy) / max(1.0, ry)) ** 2)
    g = np.clip(1.0 - dist, 0.0, 1.0) ** 2.2 * strength
    arr = np.asarray(canvas.convert("RGBA"), dtype=np.float32)
    for c in range(3):
        arr[:, :, c] = np.clip(arr[:, :, c] + rgb[c] * g, 0, 255)
    return Image.fromarray(arr.astype(np.uint8), "RGBA")


def draw_faceted_crystal(draw, cx, cy, r_x, r_y, angle_deg, base_hex, hi_hex, deep_hex, ink_w=6):
    """绘制粗焦墨描边 + 赛璐璐棱面高光的手绘东方灵晶（完全契合雾山五行粗墨画风！）。"""
    rad = math.radians(angle_deg)
    ca, sa = math.cos(rad), math.sin(rad)

    def rot(px, py):
        return (cx + px * ca - py * sa, cy + px * sa + py * ca)

    # 6角修长六棱晶轮廓
    pts = [
        rot(0, -r_y),
        rot(r_x * 0.86, -r_y * 0.36),
        rot(r_x * 0.72, r_y * 0.56),
        rot(0, r_y),
        rot(-r_x * 0.72, r_y * 0.56),
        rot(-r_x * 0.86, -r_y * 0.36),
    ]
    c_base = hex_rgb(base_hex) + (255,)
    c_hi = hex_rgb(hi_hex) + (255,)
    c_deep = hex_rgb(deep_hex) + (255,)
    c_mid = tuple(int((a + b) * 0.5) for a, b in zip(c_base[:3], c_deep[:3])) + (255,)

    draw.polygon(pts, fill=c_base)
    # 左侧受光高光面
    left_facet = [pts[0], rot(-r_x * 0.14, -r_y * 0.18), rot(-r_x * 0.18, r_y * 0.44), pts[4], pts[5]]
    draw.polygon(left_facet, fill=c_hi)
    # 右下暗面
    right_facet = [pts[0], pts[1], pts[2], pts[3], rot(r_x * 0.12, r_y * 0.32), rot(r_x * 0.10, -r_y * 0.22)]
    draw.polygon(right_facet, fill=c_deep)
    # 中心亮棱脊
    mid_facet = [pts[0], rot(r_x * 0.10, -r_y * 0.22), rot(r_x * 0.12, r_y * 0.32), pts[3], rot(-r_x * 0.18, r_y * 0.44), rot(-r_x * 0.14, -r_y * 0.18)]
    draw.polygon(mid_facet, fill=c_base)
    # 顶部白色刀锋闪光
    spec = [rot(-r_x * 0.16, -r_y * 0.62), rot(-r_x * 0.46, -r_y * 0.22), rot(-r_x * 0.26, -r_y * 0.14), rot(-r_x * 0.04, -r_y * 0.48)]
    draw.polygon(spec, fill=(255, 255, 250, 225))
    # 内棱细线
    draw.line([pts[0], rot(-r_x * 0.14, -r_y * 0.18), rot(-r_x * 0.18, r_y * 0.44), pts[3]], fill=(255, 255, 255, 130), width=max(2, ink_w // 3))
    draw.line([pts[0], rot(r_x * 0.10, -r_y * 0.22), rot(r_x * 0.12, r_y * 0.32), pts[3]], fill=(30, 22, 18, 120), width=max(2, ink_w // 3))
    # 粗焦墨外轮廓
    for i in range(len(pts)):
        draw.line([pts[i], pts[(i + 1) % len(pts)]], fill=INK, width=ink_w)
        p = pts[i]
        r = ink_w * 0.48
        draw.ellipse([p[0] - r, p[1] - r, p[0] + r, p[1] + r], fill=INK)


def draw_bagua_ring(im, cx, cy, radius, col_rgb, alpha=160, width=4):
    layer = Image.new("RGBA", im.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    c = col_rgb + (alpha,)
    c_soft = col_rgb + (alpha // 2,)
    d.ellipse([cx - radius, cy - radius, cx + radius, cy + radius], outline=c, width=width)
    r2 = radius * 0.84
    d.ellipse([cx - r2, cy - r2, cx + r2, cy + r2], outline=c_soft, width=max(2, width - 1))
    # 八边形外框 + 八卦短横纹
    oct_pts = []
    for i in range(8):
        a = math.radians(i * 45 + 22.5)
        oct_pts.append((cx + math.cos(a) * radius * 1.12, cy + math.sin(a) * radius * 1.12))
    d.polygon(oct_pts, outline=c_soft, width=max(2, width - 1))
    for i in range(8):
        a = math.radians(i * 45)
        ca, sa = math.cos(a), math.sin(a)
        tx, ty = -sa, ca
        for row in range(3):
            rr = radius * (0.89 + row * 0.055)
            bx, by = cx + ca * rr, cy + sa * rr
            span = radius * 0.12
            if ((i >> row) & 1) == 0:
                d.line([(bx - tx * span, by - ty * span), (bx + tx * span, by + ty * span)], fill=c, width=max(2, width - 1))
            else:
                d.line([(bx - tx * span, by - ty * span), (bx - tx * span * 0.22, by - ty * span * 0.22)], fill=c, width=max(2, width - 1))
                d.line([(bx + tx * span * 0.22, by + ty * span * 0.22), (bx + tx * span, by + ty * span)], fill=c, width=max(2, width - 1))
    return Image.alpha_composite(im.convert("RGBA"), layer)


def build_sect_and_shop_masters():
    sect_src = BRAIN / "ui_sect_courtyard_1796402692069.jpg"
    if sect_src.exists():
        im = cover_resize(Image.open(sect_src), 900, 1440, anchor_y=0.45)
        im = add_vignette_and_ink_frame(im, border=0, inner_gold=False, dark_edge=0.22, bottom_fade=0.14)
        im.save(UI_OUT / "ui_sect_courtyard.png")
        print("[OK] ui_sect_courtyard.png")

    shop_src = BRAIN / "ui_shopkeeper_banner_1796402692549.jpg"
    if shop_src.exists():
        im = cover_resize(Image.open(shop_src), 1024, 420, anchor_y=0.38)
        im = add_vignette_and_ink_frame(im, border=6, inner_gold=True, dark_edge=0.24, bottom_fade=0.22)
        im.save(UI_OUT / "ui_shopkeeper_banner.png")
        print("[OK] ui_shopkeeper_banner.png")


def build_dungeon_banners():
    bg_far = Image.open(ART / "Bg" / "bg_far.png").convert("RGBA")
    bg_mid = Image.open(ART / "Bg" / "bg_mid.png").convert("RGBA")
    sect_im = Image.open(BRAIN / "ui_sect_courtyard_1796402692069.jpg").convert("RGBA") if (BRAIN / "ui_sect_courtyard_1796402692069.jpg").exists() else bg_far
    boss = Image.open(ART / "Enemies" / "boss_treant.png").convert("RGBA")
    knight = Image.open(ART / "Enemies" / "en_knight.png").convert("RGBA")
    wolf = Image.open(ART / "Enemies" / "en_wolf.png").convert("RGBA")
    cleave = Image.open(ART / "Fx" / "fx_earth_cleave_1.png").convert("RGBA")
    wp5 = Image.open(ART / "Equip" / "wp_t5.png").convert("RGBA")

    W, H = 960, 224

    # 0. 灵尘矿脉（深翠碧洞 + 璀璨灵晶丛 + 矿脉铁卫）
    b0 = grade_color(cover_resize(bg_far, W, H, 0.60), (0.36, 0.62, 0.72), sat=1.2, contrast=1.22, bright=0.82)
    b0 = add_radial_glow(b0, 220, 120, 260, 140, (48, 225, 240), 0.52)
    b0 = add_radial_glow(b0, 410, 150, 200, 120, (255, 190, 68), 0.38)
    cr_layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(cr_layer)
    draw_faceted_crystal(d, 108, 152, 34, 88, -22, "20C8E8", "A8F8FF", "0F6482", 5)
    draw_faceted_crystal(d, 178, 134, 42, 106, 8, "32E2F5", "D2FFFF", "167B96", 6)
    draw_faceted_crystal(d, 250, 162, 32, 82, 26, "F5B82E", "FFF29C", "9E620C", 5)
    draw_faceted_crystal(d, 855, 150, 36, 92, -16, "28D4EB", "B6FBFF", "126880", 5)
    b0 = Image.alpha_composite(b0, cr_layer)
    kn = knight.resize((210, 210), Image.LANCZOS)
    b0.alpha_composite(kn, (310, 18))
    b0 = add_vignette_and_ink_frame(b0, border=6, inner_gold=True, dark_edge=0.40)
    b0.save(UI_OUT / "dg_banner_0.png")

    # 1. 妖王悬赏（赤焰炼狱 + 炎魔牛王特写 + 崩山烈焰）
    b1 = grade_color(cover_resize(bg_far, W, H, 0.45), (0.88, 0.34, 0.24), sat=1.35, contrast=1.28, bright=0.72)
    b1 = add_radial_glow(b1, 250, 120, 310, 160, (255, 95, 28), 0.62)
    cl = cleave.resize((480, 220), Image.LANCZOS)
    b1.alpha_composite(cl, (120, 14))
    bs = boss.resize((300, 300), Image.LANCZOS)
    b1.alpha_composite(bs, (115, -28))
    b1 = add_vignette_and_ink_frame(b1, border=6, inner_gold=True, dark_edge=0.45)
    b1.save(UI_OUT / "dg_banner_1.png")

    # 2. 无尽剑塔（幽蓝云海剑塔 + 八卦剑意光轮 + 太古神剑）
    # 裁取宗门山门右侧云海古塔区域！
    sw, sh = sect_im.size
    tower_crop = sect_im.crop((int(sw * 0.40), int(sh * 0.28), sw, int(sh * 0.62)))
    b2 = grade_color(cover_resize(tower_crop, W, H, 0.42), (0.64, 0.78, 1.05), sat=1.15, contrast=1.18, bright=0.86)
    b2 = add_radial_glow(b2, 240, 112, 260, 145, (142, 92, 255), 0.46)
    b2 = draw_bagua_ring(b2, 240, 112, 86, (182, 232, 255), alpha=155, width=3)
    s5 = wp5.resize((210, 210), Image.LANCZOS).rotate(-32, expand=True, resample=Image.BICUBIC)
    b2.alpha_composite(s5, (140, -18))
    b2 = add_vignette_and_ink_frame(b2, border=6, inner_gold=True, dark_edge=0.38)
    b2.save(UI_OUT / "dg_banner_2.png")

    # 3. 侠客演武场（暖金夕阳群峰 + 银杏古栈 + 影狼铁卫对峙，绝不透明露黑底！）
    b3_sky = grade_color(cover_resize(bg_far, W, H, 0.45), (1.12, 0.86, 0.56), sat=1.18, contrast=1.14, bright=0.88)
    b3_mid = grade_color(cover_resize(bg_mid, W, H, 0.62), (1.06, 0.90, 0.66), sat=1.22, contrast=1.16, bright=0.92)
    b3 = Image.alpha_composite(b3_sky, b3_mid)
    b3 = add_radial_glow(b3, 280, 110, 290, 155, (255, 204, 88), 0.45)
    wf = wolf.resize((205, 205), Image.LANCZOS)
    b3.alpha_composite(wf, (95, 28))
    b3.alpha_composite(kn, (270, 16))
    b3 = add_vignette_and_ink_frame(b3, border=6, inner_gold=True, dark_edge=0.35)
    b3.save(UI_OUT / "dg_banner_3.png")
    print("[OK] dg_banner_0..3.png")


def build_stage_and_altar_bgs():
    bg_far = Image.open(ART / "Bg" / "bg_far.png").convert("RGBA")
    sect_im = Image.open(BRAIN / "ui_sect_courtyard_1796402692069.jpg").convert("RGBA") if (BRAIN / "ui_sect_courtyard_1796402692069.jpg").exists() else bg_far

    # 1. 剑灵全幅展示圣坛底图 (1080x680)：深幽墨青仙山 + 顶部天光 + 中心八卦光环 + 古石莲台！
    W, H = 1080, 680
    sp_bg = grade_color(cover_resize(bg_far, W, H, 0.45), (0.34, 0.44, 0.56), sat=1.10, contrast=1.24, bright=0.72)
    sp_bg = add_radial_glow(sp_bg, W * 0.5, H * 0.36, 360, 260, (72, 210, 240), 0.48)
    sp_bg = add_radial_glow(sp_bg, W * 0.5, H * 0.72, 320, 110, (255, 206, 102), 0.36)
    sp_bg = draw_bagua_ring(sp_bg, W * 0.5, H * 0.40, 165, (148, 232, 255), alpha=125, width=4)

    # 底部雕刻石台（椭圆多层石阶 + 焦墨厚边）
    dais = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    dd = ImageDraw.Draw(dais)
    cx, cy = W // 2, int(H * 0.77)
    dd.ellipse([cx - 290, cy - 42, cx + 290, cy + 78], fill=(42, 36, 32, 245), outline=INK, width=6)
    dd.ellipse([cx - 246, cy - 52, cx + 246, cy + 52], fill=(76, 66, 56, 255), outline=INK, width=5)
    dd.ellipse([cx - 208, cy - 46, cx + 208, cy + 38], fill=(116, 102, 84, 255), outline=(228, 198, 126, 220), width=3)
    dd.ellipse([cx - 155, cy - 32, cx + 155, cy + 24], outline=(105, 235, 255, 190), width=4)
    sp_bg = Image.alpha_composite(sp_bg, dais)
    sp_bg = add_vignette_and_ink_frame(sp_bg, border=0, inner_gold=False, dark_edge=0.40, bottom_fade=0.18)
    sp_bg.save(UI_OUT / "ui_spirit_stage_bg.png")

    # 2. 符文刻印灵台底图 (1080x1180)：古铜墨殿 + 八卦天穹 + 中央悬浮符文灵晶祭坛！
    W2, H2 = 1080, 1180
    sw, sh = sect_im.size
    top_bagua = sect_im.crop((0, 0, sw, int(sh * 0.56)))
    eng_bg = grade_color(cover_resize(top_bagua, W2, H2, 0.30), (0.45, 0.42, 0.62), sat=1.18, contrast=1.25, bright=0.68)
    eng_bg = add_radial_glow(eng_bg, W2 * 0.5, H2 * 0.43, 390, 390, (70, 215, 255), 0.54)
    eng_bg = add_radial_glow(eng_bg, W2 * 0.5, H2 * 0.43, 210, 210, (255, 214, 112), 0.42)
    eng_bg = draw_bagua_ring(eng_bg, W2 * 0.5, H2 * 0.43, 235, (140, 236, 255), alpha=165, width=5)
    eng_bg = draw_bagua_ring(eng_bg, W2 * 0.5, H2 * 0.43, 150, (255, 224, 130), alpha=170, width=4)

    altar = Image.new("RGBA", (W2, H2), (0, 0, 0, 0))
    da = ImageDraw.Draw(altar)
    # 祭坛底座
    ax, ay = W2 // 2, int(H2 * 0.68)
    da.polygon([(ax - 240, ay + 70), (ax - 180, ay - 22), (ax + 180, ay - 22), (ax + 240, ay + 70)], fill=(54, 42, 34, 255), outline=INK, width=6)
    da.ellipse([ax - 210, ay - 46, ax + 210, ay + 24], fill=(92, 74, 56, 255), outline=INK, width=5)
    da.ellipse([ax - 150, ay - 32, ax + 150, ay + 14], fill=(56, 156, 178, 225), outline=(215, 252, 255, 230), width=4)
    # 中央悬浮巨型太古符文主晶
    draw_faceted_crystal(da, ax, int(H2 * 0.42), 78, 165, 0, "2AD8F5", "D8FFFF", "106488", 7)
    draw_faceted_crystal(da, ax - 115, int(H2 * 0.46), 30, 74, -24, "B96BFF", "F0D4FF", "5C2694", 5)
    draw_faceted_crystal(da, ax + 115, int(H2 * 0.46), 30, 74, 24, "FFB836", "FFF4B0", "9E540C", 5)
    eng_bg = Image.alpha_composite(eng_bg, altar)
    eng_bg = add_vignette_and_ink_frame(eng_bg, border=0, inner_gold=False, dark_edge=0.42, bottom_fade=0.22)
    eng_bg.save(UI_OUT / "ui_engraving_altar_bg.png")

    # 3. 灵脉洞穴探索/打磨背景 (1080x1180)：以真手绘水墨峭壁奇峰为基底染深碧灵雾 + 两侧峭壁晶簇 + 中央聚灵石台！
    cav_crop = sect_im.crop((0, int(sh * 0.14), sw, int(sh * 0.80)))
    cav_bg = grade_color(cover_resize(cav_crop, W2, H2, 0.48), (0.30, 0.56, 0.64), sat=1.24, contrast=1.28, bright=0.68)
    cav_bg = add_radial_glow(cav_bg, W2 * 0.5, H2 * 0.40, 440, 400, (55, 235, 215), 0.52)
    cav_bg = add_radial_glow(cav_bg, W2 * 0.14, H2 * 0.50, 240, 280, (68, 215, 255), 0.46)
    cav_bg = add_radial_glow(cav_bg, W2 * 0.86, H2 * 0.48, 240, 280, (255, 198, 78), 0.44)

    cav_art = Image.new("RGBA", (W2, H2), (0, 0, 0, 0))
    dc = ImageDraw.Draw(cav_art)
    # 两侧俏丽水墨峭壁晶簇（顺山崖自然生长！）
    draw_faceted_crystal(dc, 108, 490, 46, 122, 22, "24D6EE", "C8FFFF", "106A84", 6)
    draw_faceted_crystal(dc, 62, 575, 36, 92, 40, "42F0B4", "D6FFE8", "167C5A", 5)
    draw_faceted_crystal(dc, W2 - 108, 475, 48, 126, -22, "F5B82E", "FFF5AE", "9A580E", 6)
    draw_faceted_crystal(dc, W2 - 62, 565, 34, 90, -38, "B86BFF", "F0D6FF", "5C2490", 5)
    # 中央聚灵雕刻石台
    cx2, cy2 = W2 // 2, int(H2 * 0.54)
    dc.polygon([(cx2 - 220, cy2 + 64), (cx2 - 172, cy2 - 12), (cx2 + 172, cy2 - 12), (cx2 + 220, cy2 + 64)], fill=(42, 48, 52, 245), outline=INK, width=6)
    dc.ellipse([cx2 - 230, cy2 - 42, cx2 + 230, cy2 + 34], fill=(64, 76, 82, 255), outline=INK, width=5)
    dc.ellipse([cx2 - 178, cy2 - 30, cx2 + 178, cy2 + 20], fill=(42, 138, 150, 225), outline=(156, 250, 242, 225), width=4)
    cav_bg = Image.alpha_composite(cav_bg, cav_art)
    cav_bg = draw_bagua_ring(cav_bg, cx2, int(H2 * 0.36), 188, (132, 248, 236), alpha=145, width=4)
    cav_bg = add_vignette_and_ink_frame(cav_bg, border=0, inner_gold=False, dark_edge=0.38, bottom_fade=0.22)
    cav_bg.save(UI_OUT / "ui_cavern_bg.png")
    print("[OK] stage & altar backgrounds")


def build_crystals_and_system_icons():
    # 1. 5品阶手绘灵晶图标 (ic_crystal_1..5.png)
    specs = [
        (1, "2EC4F0", "C8F8FF", "14608C"),  # 蓝·寒霜灵晶
        (2, "B25CFF", "F0D2FF", "541D96"),  # 紫·紫霄灵晶
        (3, "FF9E26", "FFF0AA", "9E4608"),  # 橙·炎阳灵晶
        (4, "F24444", "FFC8BE", "8C1418"),  # 红·幽冥赤晶
        (5, "FFD84A", "FFFFD6", "A66A08"),  # 金·太古仙晶
    ]
    for idx, base, hi, deep in specs:
        im = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
        im = add_radial_glow(im, 128, 128, 108, 108, hex_rgb(base), 0.42)
        d = ImageDraw.Draw(im)
        draw_faceted_crystal(d, 84, 152, 26, 62, -26, base, hi, deep, 5)
        draw_faceted_crystal(d, 174, 152, 26, 62, 26, base, hi, deep, 5)
        draw_faceted_crystal(d, 128, 126, 48, 98, 0, base, hi, deep, 7)
        im.save(UI_OUT / f"ic_crystal_{idx}.png")

    # 2. 鎏金朱漆江湖宝箱图标 (ic_chest_gold.png)
    im = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
    im = add_radial_glow(im, 128, 126, 112, 100, (255, 208, 72), 0.55)
    d = ImageDraw.Draw(im)
    # 底座箱身
    d.rounded_rectangle([38, 118, 218, 216], radius=16, fill=(148, 42, 34, 255), outline=INK, width=7)
    # 箱盖（微开透出金光！）
    d.rounded_rectangle([30, 58, 226, 126], radius=22, fill=(178, 52, 38, 255), outline=INK, width=7)
    # 金色包边与竖带
    d.rectangle([38, 112, 218, 134], fill=(248, 198, 62, 255), outline=INK, width=5)
    d.rectangle([68, 60, 92, 214], fill=(238, 182, 48, 255), outline=INK, width=5)
    d.rectangle([164, 60, 188, 214], fill=(238, 182, 48, 255), outline=INK, width=5)
    # 中央鎏金八卦锁扣
    d.rounded_rectangle([104, 102, 152, 156], radius=10, fill=(255, 226, 102, 255), outline=INK, width=6)
    d.ellipse([118, 118, 138, 138], fill=(64, 34, 16, 255))
    # 顶部高光闪星
    d.line([(128, 22), (128, 54)], fill=(255, 250, 195, 255), width=6)
    d.line([(112, 38), (144, 38)], fill=(255, 250, 195, 255), width=6)
    im.save(UI_OUT / "ic_chest_gold.png")

    # 3. 朱红鎏金超值折扣丝带 (ui_discount_ribbon.png)
    rw, rh = 240, 64
    rb = Image.new("RGBA", (rw, rh), (0, 0, 0, 0))
    dr = ImageDraw.Draw(rb)
    pts = [(6, 8), (rw - 8, 8), (rw - 24, rh // 2), (rw - 8, rh - 8), (6, rh - 8), (18, rh // 2)]
    dr.polygon(pts, fill=(196, 36, 36, 255), outline=INK, width=5)
    dr.line([(20, 15), (rw - 22, 15)], fill=(255, 192, 102, 220), width=3)
    dr.line([(20, rh - 15), (rw - 22, rh - 15)], fill=(120, 18, 18, 220), width=3)
    rb.save(UI_OUT / "ui_discount_ribbon.png")

    # 4. 雕刻古木浮空建筑牌匾 (ui_plaque_wood.png)
    pw, ph = 320, 96
    pl = Image.new("RGBA", (pw, ph), (0, 0, 0, 0))
    dp = ImageDraw.Draw(pl)
    dp.rounded_rectangle([8, 10, pw - 8, ph - 10], radius=14, fill=(58, 38, 26, 245), outline=INK, width=6)
    dp.rounded_rectangle([18, 18, pw - 18, ph - 18], radius=9, outline=(228, 186, 102, 225), width=3)
    for rx in (28, pw - 28):
        for ry in (28, ph - 28):
            dp.ellipse([rx - 5, ry - 5, rx + 5, ry + 5], fill=(245, 206, 114, 255), outline=INK, width=2)
    pl.save(UI_OUT / "ui_plaque_wood.png")

    # 5. 8 维经脉赐福手绘圆章图标 (ic_stat_0..7.png)
    stat_pal = [
        ("E8523A", "FFF0C4"),  # 0 攻击·剑
        ("4690D8", "D8F2FF"),  # 1 防御·盾
        ("38B86A", "D6FFE2"),  # 2 生命·心
        ("F59E22", "FFF4B8"),  # 3 暴击·靶
        ("D83C68", "FFD6E2"),  # 4 暴伤·焰
        ("A842CC", "F2D4FF"),  # 5 吸血·蝠/滴
        ("28C6D6", "D0FFFF"),  # 6 攻速·疾风
        ("E8B82E", "FFFFD2"),  # 7 技伤·剑芒
    ]
    for i, (bg, fg) in enumerate(stat_pal):
        im = Image.new("RGBA", (128, 128), (0, 0, 0, 0))
        d = ImageDraw.Draw(im)
        c_bg = hex_rgb(bg) + (255,)
        c_fg = hex_rgb(fg) + (255,)
        d.ellipse([10, 10, 118, 118], fill=c_bg, outline=INK, width=6)
        d.ellipse([18, 18, 110, 110], outline=(255, 245, 215, 160), width=3)
        if i == 0:  # 剑
            d.polygon([(94, 30), (54, 82), (42, 70), (82, 28)], fill=c_fg, outline=INK, width=4)
            d.line([(34, 94), (58, 70)], fill=c_fg, width=7)
            d.line([(40, 62), (66, 88)], fill=c_fg, width=7)
        elif i == 1:  # 盾
            d.polygon([(64, 26), (96, 40), (90, 78), (64, 102), (38, 78), (32, 40)], fill=c_fg, outline=INK, width=5)
        elif i == 2:  # 气血心/十字
            d.rectangle([54, 30, 74, 98], fill=c_fg, outline=INK, width=4)
            d.rectangle([30, 54, 98, 74], fill=c_fg, outline=INK, width=4)
        elif i == 3:  # 破绽准星
            d.ellipse([34, 34, 94, 94], outline=c_fg, width=6)
            d.ellipse([54, 54, 74, 74], fill=c_fg)
            d.line([(64, 22), (64, 106)], fill=c_fg, width=4)
            d.line([(22, 64), (106, 64)], fill=c_fg, width=4)
        elif i == 4:  # 暴伤星爆
            pts = []
            for k in range(10):
                r = 38 if k % 2 == 0 else 17
                a = math.radians(k * 36 - 90)
                pts.append((64 + math.cos(a) * r, 64 + math.sin(a) * r))
            d.polygon(pts, fill=c_fg, outline=INK, width=4)
        elif i == 5:  # 吸血灵珠
            d.polygon([(64, 24), (90, 68), (82, 92), (64, 100), (46, 92), (38, 68)], fill=c_fg, outline=INK, width=5)
        elif i == 6:  # 疾风双箭
            d.polygon([(36, 40), (66, 64), (36, 88), (48, 64)], fill=c_fg, outline=INK, width=4)
            d.polygon([(64, 40), (96, 64), (64, 88), (76, 64)], fill=c_fg, outline=INK, width=4)
        else:  # 剑意四芒
            pts = [(64, 22), (75, 53), (106, 64), (75, 75), (64, 106), (53, 75), (22, 64), (53, 53)]
            d.polygon(pts, fill=c_fg, outline=INK, width=4)
        im.save(UI_OUT / f"ic_stat_{i}.png")

    print("[OK] crystals, chest, ribbon, plaque, 8 stat icons")


if __name__ == "__main__":
    UI_OUT.mkdir(parents=True, exist_ok=True)
    build_sect_and_shop_masters()
    build_dungeon_banners()
    build_stage_and_altar_bgs()
    build_crystals_and_system_icons()
    print("[DONE] All system UI art generated!")
