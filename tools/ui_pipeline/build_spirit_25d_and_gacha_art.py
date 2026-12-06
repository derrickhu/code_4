#!/usr/bin/env python3
"""
Build 2.5D Sculpted Spirit Sprites (512x512), Optical Black-Canvas Gacha & Projectile VFX,
and Luxury Rarity-Tiered Gacha Card Frames / Card Back for code_4 (《刷宝大侠》).
Uses BiRefNet (birefnet-general) for character cutouts, outer flood-fill for metallic cards,
and luminance-alpha un-premultiply for pitch-black optical VFX.
"""
import os
import sys
from collections import deque
import numpy as np
from PIL import Image, ImageDraw
from rembg import remove, new_session

ART_DIR = "/Users/huyi/.gemini/antigravity/brain/da1c3b45-dad2-48f1-abb6-fceb2d0a70a1"
PROJ = "/Users/huyi/dk_proj/code_4"
OUT_UI = os.path.join(PROJ, "Assets/Resources/Art/UI")
OUT_FX = os.path.join(PROJ, "Assets/Resources/Art/Fx")
OUT_QA = os.path.join(PROJ, "tmp")

os.makedirs(OUT_UI, exist_ok=True)
os.makedirs(OUT_FX, exist_ok=True)
os.makedirs(OUT_QA, exist_ok=True)

SPIRITS = [
    (0, "qingshuang_ice_sword_spirit_final_1796530689490.jpg"),
    (1, "xuanjia_jade_spirit_tortoise_v3_1796530683848.jpg"),
    (2, "moying_shadow_ink_fox_sprite_final_1796530677638.jpg"),
    (3, "biyu_emerald_phoenix_wide_1796530678208.jpg"),
    (4, "chixiao_crimson_flame_dragon_v2_1796530658277.jpg"),
    (5, "zhenyue_golden_dragon_turtle_v3_1796530713700.jpg"),
    (6, "youming_nirvana_phoenix_v3_1796530679817.jpg"),
    (7, "taigu_primordial_sword_sovereign_final_1796530679449.jpg"),
]

GACHA_ALTAR_SRC = "celestial_sword_summon_sanctuary_v2_1796530663836.jpg"
GACHA_VFX_SRC = "wuxia_gacha_vfx_sheet_1796530641950.jpg"
SPIRIT_PROJ_SRC = "wuxia_projectile_vfx_2x2_sheet_1796530648987.jpg"
CARD_BACK_SRC = "wuxia_card_back_1796530643016.jpg"
CARD_FRAMES_SRC = "wuxia_rarity_card_frames_2x2_clean_1796530690445.jpg"


def clean_white_fringe_and_fit(img_rgba: Image.Image, target_w: int, target_h: int, margin_ratio: float = 0.055, alpha_cutoff: int = 16) -> Image.Image:
    arr = np.array(img_rgba, dtype=np.float32)
    a = arr[:, :, 3]
    # Hard kill dust alpha
    a[a < alpha_cutoff] = 0.0
    # Un-premultiply soft white edge fringe (pixels with partial alpha that blended with white bg)
    edge_mask = (a >= alpha_cutoff) & (a < 235.0)
    if np.any(edge_mask):
        af = np.clip(a[edge_mask] / 255.0, 0.08, 1.0)
        for c in range(3):
            col = arr[:, :, c][edge_mask]
            # Remove white background contribution: col = fg * af + 255 * (1 - af)
            fg = (col - 255.0 * (1.0 - af)) / af
            arr[:, :, c][edge_mask] = np.clip(fg, 0.0, 255.0)
    arr[:, :, 3] = a
    cleaned = Image.fromarray(arr.astype(np.uint8), "RGBA")

    bbox = cleaned.getbbox()
    if bbox is None:
        return Image.new("RGBA", (target_w, target_h), (0, 0, 0, 0))
    cropped = cleaned.crop(bbox)
    cw, ch = cropped.size
    avail_w = int(target_w * (1.0 - 2.0 * margin_ratio))
    avail_h = int(target_h * (1.0 - 2.0 * margin_ratio))
    scale = min(avail_w / max(1, cw), avail_h / max(1, ch))
    nw = max(1, int(round(cw * scale)))
    nh = max(1, int(round(ch * scale)))
    resized = cropped.resize((nw, nh), Image.Resampling.LANCZOS)

    canvas = Image.new("RGBA", (target_w, target_h), (0, 0, 0, 0))
    ox = (target_w - nw) // 2
    oy = (target_h - nh) // 2
    canvas.paste(resized, (ox, oy), resized)
    return canvas


def extract_black_vfx(img_rgb: Image.Image, target_w: int, target_h: int, margin_ratio: float = 0.04, black_floor: float = 0.032, gamma: float = 0.92) -> Image.Image:
    """Luminance-alpha un-premultiply extraction from pure #000000 black canvas (zero halo!)."""
    arr = np.array(img_rgb.convert("RGB"), dtype=np.float32) / 255.0
    lum_max = np.max(arr, axis=2)
    # Suppress near-black JPEG compression floor smoothly
    alpha = np.clip((lum_max - black_floor) / max(1e-4, 1.0 - black_floor), 0.0, 1.0)
    alpha = np.power(alpha, gamma)

    # Un-premultiply color by alpha so luminous glow stays vibrant when AlphaBlended or Additively blended
    denom = np.maximum(alpha, 0.06)[:, :, None]
    rgb_out = np.clip(arr / denom, 0.0, 1.0)
    # Zero RGB where alpha is zero
    zero_mask = alpha < 0.008
    alpha[zero_mask] = 0.0
    rgb_out[zero_mask] = 0.0

    rgba = np.zeros((arr.shape[0], arr.shape[1], 4), dtype=np.uint8)
    rgba[:, :, :3] = np.round(rgb_out * 255.0).astype(np.uint8)
    rgba[:, :, 3] = np.round(alpha * 255.0).astype(np.uint8)
    im = Image.fromarray(rgba, "RGBA")

    bbox = im.getbbox()
    if bbox is None:
        return Image.new("RGBA", (target_w, target_h), (0, 0, 0, 0))
    cropped = im.crop(bbox)
    cw, ch = cropped.size
    avail_w = int(target_w * (1.0 - 2.0 * margin_ratio))
    avail_h = int(target_h * (1.0 - 2.0 * margin_ratio))
    scale = min(avail_w / max(1, cw), avail_h / max(1, ch))
    nw = max(1, int(round(cw * scale)))
    nh = max(1, int(round(ch * scale)))
    resized = cropped.resize((nw, nh), Image.Resampling.LANCZOS)

    canvas = Image.new("RGBA", (target_w, target_h), (0, 0, 0, 0))
    ox = (target_w - nw) // 2
    oy = (target_h - nh) // 2
    canvas.paste(resized, (ox, oy), resized)
    return canvas


def cut_card_outer_white(img_rgb: Image.Image, target_w: int, target_h: int, white_thresh: int = 236) -> Image.Image:
    """Clean outer-edge flood-fill removal for ornate rectangular cards on pure #FFFFFF white."""
    arr = np.array(img_rgb.convert("RGBA"), dtype=np.uint8)
    h, w, _ = arr.shape
    rgb = arr[:, :, :3].astype(np.int16)
    # Near-white and low-chroma pixels
    is_white = (rgb[:, :, 0] >= white_thresh) & (rgb[:, :, 1] >= white_thresh) & (rgb[:, :, 2] >= white_thresh)
    visited = np.zeros((h, w), dtype=bool)
    q = deque()
    for x in range(w):
        if is_white[0, x]:
            visited[0, x] = True; q.append((0, x))
        if is_white[h - 1, x]:
            visited[h - 1, x] = True; q.append((h - 1, x))
    for y in range(h):
        if is_white[y, 0] and not visited[y, 0]:
            visited[y, 0] = True; q.append((y, 0))
        if is_white[y, w - 1] and not visited[y, w - 1]:
            visited[y, w - 1] = True; q.append((y, w - 1))

    while q:
        cy, cx = q.popleft()
        for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
            if 0 <= ny < h and 0 <= nx < w and not visited[ny, nx] and is_white[ny, nx]:
                visited[ny, nx] = True
                q.append((ny, nx))

    # Also softly remove 1px white-fringe neighbor of exterior mask
    ext = visited
    # Soft feather 1px border of remaining card where brightness > 210 & low sat
    dilated = ext.copy()
    dilated[1:, :] |= ext[:-1, :]
    dilated[:-1, :] |= ext[1:, :]
    dilated[:, 1:] |= ext[:, :-1]
    dilated[:, :-1] |= ext[:, 1:]
    border = dilated & (~ext)
    lum = (rgb[:, :, 0] + rgb[:, :, 1] + rgb[:, :, 2]) / 3.0
    sat = np.max(rgb, axis=2) - np.min(rgb, axis=2)

    alpha = np.full((h, w), 255, dtype=np.uint8)
    alpha[ext] = 0
    # Softly remove faint white drop-shadow halo along card rim
    fringe_kill = border & (lum > 185) & (sat < 26)
    alpha[fringe_kill] = 0
    # Second pass tiny grey drop-shadow cleanup right outside corners
    ext2 = (alpha == 0)
    dil2 = ext2.copy()
    dil2[1:, :] |= ext2[:-1, :]
    dil2[:-1, :] |= ext2[1:, :]
    dil2[:, 1:] |= ext2[:, :-1]
    dil2[:, :-1] |= ext2[:, 1:]
    border2 = dil2 & (~ext2)
    alpha[border2 & (lum > 205) & (sat < 20)] = 0

    arr[:, :, 3] = alpha
    im = Image.fromarray(arr, "RGBA")
    bbox = im.getbbox()
    if bbox is None:
        return Image.new("RGBA", (target_w, target_h), (0, 0, 0, 0))
    cropped = im.crop(bbox)
    return cropped.resize((target_w, target_h), Image.Resampling.LANCZOS)


def slice_2x2(img: Image.Image):
    w, h = img.size
    hw, hh = w // 2, h // 2
    return [
        img.crop((0, 0, hw, hh)),
        img.crop((hw, 0, w, hh)),
        img.crop((0, hh, hw, h)),
        img.crop((hw, hh, w, h)),
    ]


def make_dark_sheet(items, cols, cell_w, cell_h, out_path):
    rows = (len(items) + cols - 1) // cols
    sheet = Image.new("RGBA", (cols * cell_w, rows * cell_h), (24, 28, 36, 255))
    draw = ImageDraw.Draw(sheet)
    for idx, (label, im) in enumerate(items):
        r, c = divmod(idx, cols)
        x0, y0 = c * cell_w, r * cell_h
        # Checkerboard dark slate subtle tile
        draw.rectangle([x0 + 4, y0 + 4, x0 + cell_w - 5, y0 + cell_h - 5], fill=(32, 37, 48, 255), outline=(64, 72, 88, 255))
        # Fit image into cell with label strip at bottom
        max_w, max_h = cell_w - 24, cell_h - 44
        iw, ih = im.size
        sc = min(max_w / max(1, iw), max_h / max(1, ih))
        nw, nh = max(1, int(iw * sc)), max(1, int(ih * sc))
        res = im.resize((nw, nh), Image.Resampling.LANCZOS)
        sheet.paste(res, (x0 + (cell_w - nw) // 2, y0 + 10 + (max_h - nh) // 2), res)
        draw.text((x0 + 12, y0 + cell_h - 26), label, fill=(235, 224, 195, 255))
    sheet.convert("RGB").save(out_path, quality=92)


def main():
    print("[1/5] Loading BiRefNet (birefnet-general, CPU) session...", flush=True)
    session = new_session("birefnet-general", providers=["CPUExecutionProvider"])

    spirit_qa = []
    for sid, fname in SPIRITS:
        src_path = os.path.join(ART_DIR, fname)
        im = Image.open(src_path).convert("RGBA")
        cut = remove(im, session=session)
        out = clean_white_fringe_and_fit(cut, 512, 512, margin_ratio=0.055, alpha_cutoff=16)
        dst_path = os.path.join(OUT_UI, f"spirit_{sid}.png")
        out.save(dst_path, optimize=True)
        spirit_qa.append((f"spirit_{sid} (512)", out))
        print(f"  [OK] spirit_{sid}.png -> {os.path.getsize(dst_path) // 1024} KB")

    make_dark_sheet(spirit_qa, 4, 300, 320, os.path.join(OUT_QA, "_qa_spirits_25d_dark.png"))

    print("[2/5] Exporting gacha_altar_bg.png...")
    altar_im = Image.open(os.path.join(ART_DIR, GACHA_ALTAR_SRC)).convert("RGB")
    altar_im = altar_im.resize((960, 1280), Image.Resampling.LANCZOS)
    altar_path = os.path.join(OUT_UI, "gacha_altar_bg.png")
    altar_im.save(altar_path, optimize=True)
    print(f"  [OK] gacha_altar_bg.png -> {os.path.getsize(altar_path) // 1024} KB")

    print("[3/5] Extracting optical black-canvas Gacha VFX...")
    gacha_vfx_quads = slice_2x2(Image.open(os.path.join(ART_DIR, GACHA_VFX_SRC)))
    gacha_vfx_specs = [
        ("fx_gacha_mandala", 512, 512, 0.03),
        ("fx_gacha_burst", 512, 512, 0.02),
        ("fx_gacha_meteor", 512, 256, 0.03),
        ("fx_gacha_crack", 512, 512, 0.03),
    ]
    gacha_qa = []
    for quad, (name, tw, th, m) in zip(gacha_vfx_quads, gacha_vfx_specs):
        out = extract_black_vfx(quad, tw, th, margin_ratio=m, black_floor=0.035, gamma=0.90)
        dst = os.path.join(OUT_UI, f"{name}.png")
        out.save(dst, optimize=True)
        gacha_qa.append((name, out))
        print(f"  [OK] {name}.png -> {os.path.getsize(dst) // 1024} KB")

    print("[4/5] Extracting optical black-canvas Spirit Projectile VFX...")
    proj_quads = slice_2x2(Image.open(os.path.join(ART_DIR, SPIRIT_PROJ_SRC)))
    proj_names = [
        "fx_spirit_proj_ice",
        "fx_spirit_proj_fox",
        "fx_spirit_proj_flame",
        "fx_spirit_proj_sword",
    ]
    for quad, name in zip(proj_quads, proj_names):
        out = extract_black_vfx(quad, 512, 256, margin_ratio=0.04, black_floor=0.032, gamma=0.88)
        dst = os.path.join(OUT_FX, f"{name}.png")
        out.save(dst, optimize=True)
        gacha_qa.append((name, out))
        print(f"  [OK] FX/{name}.png -> {os.path.getsize(dst) // 1024} KB")

    print("[5/5] Cutting Gacha Card Back & 4 Tiered Rarity Card Frames...")
    card_back = cut_card_outer_white(Image.open(os.path.join(ART_DIR, CARD_BACK_SRC)), 384, 512, white_thresh=232)
    cb_path = os.path.join(OUT_UI, "gacha_card_back.png")
    card_back.save(cb_path, optimize=True)
    gacha_qa.append(("gacha_card_back", card_back))
    print(f"  [OK] gacha_card_back.png -> {os.path.getsize(cb_path) // 1024} KB")

    frame_quads = slice_2x2(Image.open(os.path.join(ART_DIR, CARD_FRAMES_SRC)))
    frame_names = [
        "gacha_frame_rare",
        "gacha_frame_epic",
        "gacha_frame_legendary",
        "gacha_frame_mythic",
    ]
    for quad, name in zip(frame_quads, frame_names):
        out = cut_card_outer_white(quad, 384, 512, white_thresh=232)
        dst = os.path.join(OUT_UI, f"{name}.png")
        out.save(dst, optimize=True)
        gacha_qa.append((name, out))
        print(f"  [OK] {name}.png -> {os.path.getsize(dst) // 1024} KB")

    make_dark_sheet(gacha_qa, 4, 280, 300, os.path.join(OUT_QA, "_qa_gacha_assets_dark.png"))
    print("DONE! QA sheets written to tmp/_qa_spirits_25d_dark.png & tmp/_qa_gacha_assets_dark.png")


if __name__ == "__main__":
    main()
