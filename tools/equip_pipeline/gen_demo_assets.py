#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
ShadowForge (code_4) 第一期核心 Demo 美术资产批量生产 + BiRefNet 抠图 + 标准化锚点校准 + 拼装质检管线。
用法：
  /usr/bin/python3 gen_demo_assets.py [--only key1,key2] [--skip-gen] [--skip-rembg]
"""
import argparse
import concurrent.futures
import os
import subprocess
import sys
import time
from pathlib import Path
from PIL import Image
import numpy as np

ROOT = Path(__file__).resolve().parents[2]  # code_4
RAW_DIR = ROOT / "tools" / "equip_pipeline" / "raw"
NOBG_DIR = ROOT / "tools" / "equip_pipeline" / "nobg"
PREVIEW_DIR = ROOT / "tools" / "equip_pipeline" / "preview"
ART_RES = ROOT / "Assets" / "Resources" / "Art"
VERTEX_GEN = Path.home() / ".cursor" / "skills" / "vertex-media" / "scripts" / "generate.py"
MODEL = "gemini-2.5-flash-image"

STYLE_EQUIP = (
    "2D dark fantasy chibi Q-version RPG game equipment sprite, "
    "bold clean dark brown-black ink outlines, vibrant cel-shaded comic hand-painted style "
    "like Castle Crashers and Diablo chibi cartoon, crisp metallic and glowing highlights, "
    "single isolated equipment piece centered on pure solid flat #FFFFFF white background, "
    "NO mannequin, NO human body, NO drop shadow, NO ground, NO text, NO labels, NO watermark, NO frame."
)

STYLE_CHAR = (
    "2D dark fantasy chibi Q-version RPG game character sprite, 2.3-head-tall cute fierce proportion, "
    "bold clean dark brown-black ink outlines, vibrant cel-shaded comic illustration style, "
    "isolated centered on pure solid flat #FFFFFF white background, "
    "NO drop shadow, NO ground, NO text, NO labels, NO watermark, NO frame."
)

STYLE_ICON = (
    "2D dark fantasy RPG game icon, bold clean dark ink outlines, vibrant glowing cel-shaded comic style, "
    "square composition with rich dark frame-less artwork filling the canvas, "
    "NO text, NO letters, NO numbers, NO watermark."
)

# (key, rel_out_path, aspect, rembg, spec_type, prompt)
# spec_type 控制标准化画布尺寸与锚点对齐方式
ASSETS = [
    # ==================== 主角底模 ====================
    ("hero_head", "Hero/hero_head.png", "1:1", True, "helmet",
     f"{STYLE_CHAR} Only the detached chibi warrior head facing 3/4 right, spiky silver-white hair, dark cloth blindfold over eyes with cool confident smirk, pale skin, NO neck, NO body, NO shoulders."),
    ("hero_body", "Hero/hero_body.png", "1:1", True, "chest",
     f"{STYLE_CHAR} Only a bare chibi warrior torso and dark grey shorts facing 3/4 right, muscular cute little chest, NO head, NO arms, NO legs, clean flat stump connections."),
    ("hero_arm", "Hero/hero_arm.png", "1:1", True, "arm",
     f"{STYLE_CHAR} Only a single short chibi bare muscular arm with clenched fist hanging vertically downward, facing right, NO torso, NO shoulder pad."),
    ("hero_leg", "Hero/hero_leg.png", "1:1", True, "boots",
     f"{STYLE_CHAR} Only a single short chibi bare leg and foot facing right in side profile, simple stout shape, NO shorts, NO torso."),

    # ==================== 6 把阶梯巨剑武器 (竖直朝上, 剑柄在下) ====================
    ("wp_t0", "Equip/wp_t0.png", "1:1", True, "weapon",
     f"{STYLE_EQUIP} A chunky oversized rustic iron broadsword pointing strictly straight vertically upward (0 degrees), chipped weathered grey steel blade, wrapped brown leather hilt at bottom."),
    ("wp_t1", "Equip/wp_t1.png", "1:1", True, "weapon",
     f"{STYLE_EQUIP} A chunky oversized dark forest ranger greatsword pointing strictly straight vertically upward (0 degrees), dark bronze crossguard with emerald green gem, sleek curved steel blade with carved runes."),
    ("wp_t2", "Equip/wp_t2.png", "1:1", True, "weapon",
     f"{STYLE_EQUIP} A chunky oversized paladin knight greatsword pointing strictly straight vertically upward (0 degrees), gleaming silver-blue broad blade with glowing cyan magic runes, ornate gold winged crossguard."),
    ("wp_t3", "Equip/wp_t3.png", "1:1", True, "weapon",
     f"{STYLE_EQUIP} A chunky oversized necromancer bone reaper greatsword pointing strictly straight vertically upward (0 degrees), jagged dark purple-black blade fused with pale skull crossguard and glowing violet soul energy."),
    ("wp_t4", "Equip/wp_t4.png", "1:1", True, "weapon",
     f"{STYLE_EQUIP} A chunky oversized volcanic magma warlord greatsword pointing strictly straight vertically upward (0 degrees), cracked black obsidian colossal blade glowing with bright molten orange-red lava veins and fire aura."),
    ("wp_t5", "Equip/wp_t5.png", "1:1", True, "weapon",
     f"{STYLE_EQUIP} A mythic oversized cosmic void-god greatsword pointing strictly straight vertically upward (0 degrees), ornate dark-gold celestial hilt, radiant purple-gold crystalline blade with floating starlight shards."),

    # ==================== 5 顶阶梯头盔 (3/4 朝右, 底部中空方便戴头) ====================
    ("helm_t1", "Equip/helm_t1.png", "1:1", True, "helmet",
     f"{STYLE_EQUIP} A forest ranger dark green leather hood and bronze brow guard helmet facing 3/4 right, open bottom visor area so a chibi face shows underneath, rugged stitching."),
    ("helm_t2", "Equip/helm_t2.png", "1:1", True, "helmet",
     f"{STYLE_EQUIP} A paladin steel knight helmet with blue crest plume and gold trim facing 3/4 right, open lower face gap, gleaming silver-blue armor plates."),
    ("helm_t3", "Equip/helm_t3.png", "1:1", True, "helmet",
     f"{STYLE_EQUIP} A dark bone reaper horned skull crown helmet facing 3/4 right, dark iron and pale bone horns with glowing purple rune gem on forehead, open jaw area."),
    ("helm_t4", "Equip/helm_t4.png", "1:1", True, "helmet",
     f"{STYLE_EQUIP} A lava warlord dark obsidian bull-horned battle helmet facing 3/4 right, glowing molten orange cracks and fiery crest spikes, open face cutout."),
    ("helm_t5", "Equip/helm_t5.png", "1:1", True, "helmet",
     f"{STYLE_EQUIP} A mythic celestial void king winged crown helmet facing 3/4 right, dark gold halo horns with luminous purple-cyan starlight crystals, open face cutout."),

    # ==================== 6 件阶梯胸甲 (3/4 朝右, 无头无臂) ====================
    ("chest_t0", "Equip/chest_t0.png", "1:1", True, "chest",
     f"{STYLE_EQUIP} A tattered beige linen adventurer tunic vest with a simple brown leather strap facing 3/4 right, short chibi torso shape, sleeveless, NO arms, NO head."),
    ("chest_t1", "Equip/chest_t1.png", "1:1", True, "chest",
     f"{STYLE_EQUIP} A dark green studded leather ranger cuirass chest armor with bronze buckles facing 3/4 right, short chibi torso shape, sleeveless, NO arms, NO head."),
    ("chest_t2", "Equip/chest_t2.png", "1:1", True, "chest",
     f"{STYLE_EQUIP} A gleaming silver-blue paladin heavy plate breastplate with golden lion crest facing 3/4 right, short chibi torso shape, sleeveless, NO arms, NO head."),
    ("chest_t3", "Equip/chest_t3.png", "1:1", True, "chest",
     f"{STYLE_EQUIP} A dark purple-iron ribcage bone-spiked necromancer breastplate with glowing violet core facing 3/4 right, short chibi torso shape, sleeveless, NO arms, NO head."),
    ("chest_t4", "Equip/chest_t4.png", "1:1", True, "chest",
     f"{STYLE_EQUIP} A black obsidian magma warlord heavy breastplate with glowing molten orange lava cracks across the chest facing 3/4 right, short chibi torso shape, sleeveless, NO arms, NO head."),
    ("chest_t5", "Equip/chest_t5.png", "1:1", True, "chest",
     f"{STYLE_EQUIP} A mythic dark-gold and deep violet celestial void emperor breastplate with radiant cyan-purple star core facing 3/4 right, short chibi torso shape, sleeveless, NO arms, NO head."),

    # ==================== 5 件阶梯肩甲 (单侧弧形霸气护肩) ====================
    ("shld_t1", "Equip/shld_t1.png", "1:1", True, "shoulder",
     f"{STYLE_EQUIP} A single curved dark green leather and bronze ranger shoulder pauldron armor piece, layered plates, side view."),
    ("shld_t2", "Equip/shld_t2.png", "1:1", True, "shoulder",
     f"{STYLE_EQUIP} A single heavy gleaming silver-blue knight shoulder pauldron with gold rim and ridge spike, bold silhouette."),
    ("shld_t3", "Equip/shld_t3.png", "1:1", True, "shoulder",
     f"{STYLE_EQUIP} A single jagged dark iron and pale skull-bone spiked shoulder pauldron with glowing violet rune, bold silhouette."),
    ("shld_t4", "Equip/shld_t4.png", "1:1", True, "shoulder",
     f"{STYLE_EQUIP} A single massive black obsidian horned shoulder pauldron glowing with molten orange lava fissures, fierce silhouette."),
    ("shld_t5", "Equip/shld_t5.png", "1:1", True, "shoulder",
     f"{STYLE_EQUIP} A single mythic ornate dark-gold winged celestial shoulder pauldron with glowing purple starlight crystal, majestic silhouette."),

    # ==================== 6 只阶梯护腕/拳套 ====================
    ("glv_t0", "Equip/glv_t0.png", "1:1", True, "gloves",
     f"{STYLE_EQUIP} A single simple brown leather wrapped bracer gauntlet fist, compact chibi shape."),
    ("glv_t1", "Equip/glv_t1.png", "1:1", True, "gloves",
     f"{STYLE_EQUIP} A single dark green leather archer bracer with bronze studs, compact chibi gauntlet."),
    ("glv_t2", "Equip/glv_t2.png", "1:1", True, "gloves",
     f"{STYLE_EQUIP} A single gleaming silver-blue steel knight gauntlet with gold knuckle guard, compact chibi shape."),
    ("glv_t3", "Equip/glv_t3.png", "1:1", True, "gloves",
     f"{STYLE_EQUIP} A single dark purple iron clawed bone gauntlet with violet glow, compact chibi shape."),
    ("glv_t4", "Equip/glv_t4.png", "1:1", True, "gloves",
     f"{STYLE_EQUIP} A single black obsidian magma gauntlet with glowing orange lava cracks, compact chibi shape."),
    ("glv_t5", "Equip/glv_t5.png", "1:1", True, "gloves",
     f"{STYLE_EQUIP} A single mythic dark-gold celestial void gauntlet with glowing purple-cyan energy gem, compact chibi shape."),

    # ==================== 6 只阶梯战靴 (单只侧面朝右) ====================
    ("boot_t0", "Equip/boot_t0.png", "1:1", True, "boots",
     f"{STYLE_EQUIP} A single worn brown cloth-wrapped adventurer boot in side profile facing right, flat sole at bottom, stubby chibi proportion."),
    ("boot_t1", "Equip/boot_t1.png", "1:1", True, "boots",
     f"{STYLE_EQUIP} A single dark green cuffed leather ranger boot with bronze buckle in side profile facing right, flat sole at bottom, stubby chibi proportion."),
    ("boot_t2", "Equip/boot_t2.png", "1:1", True, "boots",
     f"{STYLE_EQUIP} A single heavy silver-blue steel paladin armored greave boot with gold trim in side profile facing right, flat sole at bottom, stubby chibi proportion."),
    ("boot_t3", "Equip/boot_t3.png", "1:1", True, "boots",
     f"{STYLE_EQUIP} A single dark purple-black bone-spiked armored boot with violet rune in side profile facing right, flat sole at bottom, stubby chibi proportion."),
    ("boot_t4", "Equip/boot_t4.png", "1:1", True, "boots",
     f"{STYLE_EQUIP} A single black obsidian magma warlord heavy armored boot with glowing orange cracks in side profile facing right, flat sole at bottom, stubby chibi proportion."),
    ("boot_t5", "Equip/boot_t5.png", "1:1", True, "boots",
     f"{STYLE_EQUIP} A single mythic dark-gold celestial winged armored boot with purple starlight glow in side profile facing right, flat sole at bottom, stubby chibi proportion."),

    # ==================== 2 对神话光翼 (单侧向右上方展开) ====================
    ("wing_t4", "Equip/wing_t4.png", "1:1", True, "wing",
     f"{STYLE_EQUIP} A single dramatic demonic magma dragon wing extending from the bottom-left root toward the upper-right, jagged black obsidian bones with glowing fiery orange-red flame membrane."),
    ("wing_t5", "Equip/wing_t5.png", "1:1", True, "wing",
     f"{STYLE_EQUIP} A single majestic mythic celestial seraph-void wing extending from the bottom-left root toward the upper-right, ornate dark-gold armor frame with radiant glowing purple-cyan energy feathers."),

    # ==================== 4 种原创暗黑小怪 + 1 关底大 Boss (朝左面向主角) ====================
    ("en_goblin", "Enemies/en_goblin.png", "1:1", True, "enemy",
     f"{STYLE_CHAR} Full-body fierce funny chibi goblin miner monster facing left, reddish-bronze skin, crooked iron bucket helmet, ragged brown tunic, swinging a rusty mining pickaxe, dynamic battle stance."),
    ("en_wolf", "Enemies/en_wolf.png", "1:1", True, "enemy",
     f"{STYLE_CHAR} Full-body ferocious chibi dark shadow direwolf monster facing left, dark purple-charcoal shaggy fur, glowing crimson eyes, bared white fangs, crouched lunging battle stance."),
    ("en_archer", "Enemies/en_archer.png", "1:1", True, "enemy",
     f"{STYLE_CHAR} Full-body sinister chibi swamp skeleton archer monster facing left, hooded tattered toxic-green cloak, glowing teal eyes, aiming a curved bone bow with glowing poison arrow."),
    ("en_knight", "Enemies/en_knight.png", "1:1", True, "enemy",
     f"{STYLE_CHAR} Full-body bulky chibi undead grave-warden heavy elite knight monster facing left, cracked dark iron armor, carrying a massive chained tombstone tower shield and heavy warhammer."),
    ("boss_treant", "Enemies/boss_treant.png", "1:1", True, "boss",
     f"{STYLE_CHAR} Full-body colossal terrifying chibi-stylized corrupted abyssal ancient treant golem BOSS monster facing left, gnarled dark bark body, glowing ghostly emerald-green runes and fire eyes, massive clawed root fists."),

    # ==================== 3 层暗黑幽林视差背景 (16:9 横版) ====================
    ("bg_far", "Bg/bg_far.png", "16:9", False, "bg_far",
     "2D side-scrolling dark fantasy cartoon forest background illustration, style of Castle Crashers and Don't Starve, tall stylized mossy ancient forest tree trunks in muted olive-green and deep teal shadows, atmospheric misty light rays filtering through canopy, clean bold comic linework, NO ground strip at bottom, NO characters, NO UI, NO text, horizontally tileable feel."),
    ("bg_mid", "Bg/bg_mid.png", "16:9", True, "bg_mid",
     "2D side-scrolling game midground silhouettes strip on pure solid flat #FFFFFF white background, stylized dark fantasy mossy ancient stone ruins, carved rune pillars, gnarled tree roots and dark green bushes arranged neatly along the bottom edge, bold dark ink outlines, cel-shaded cartoon style, NO sky, NO characters, NO text."),
    ("bg_ground", "Bg/bg_ground.png", "16:9", False, "bg_ground",
     "2D side-scrolling platformer ground cross-section texture strip filling the image horizontally, top 28% lush vibrant mossy dark-green stylized cartoon grass turf with bold dark ink outline, bottom 72% deep rich dark brown soil with embedded ancient grey cobblestones and roots, flat front side view, horizontally seamless tileable, NO sky, NO characters, NO text."),

    # ==================== 头像 / 3 技能 / 5 饰品图标 ====================
    ("hero_avatar", "Icons/hero_avatar.png", "1:1", False, "icon",
     f"{STYLE_ICON} Close-up portrait avatar of a fierce cute chibi dark-fantasy warrior with spiky silver-white hair, dark cloth blindfold, confident grin, glowing crimson dark aura background."),
    ("skill_slash", "Icons/skill_slash.png", "1:1", False, "icon",
     f"{STYLE_ICON} RPG active skill icon depicting a blazing cyan-white heavy sword slash arc cutting through dark red energy, dynamic diagonal impact flash."),
    ("skill_whirlwind", "Icons/skill_whirlwind.png", "1:1", False, "icon",
     f"{STYLE_ICON} RPG active skill icon depicting a fierce spinning blue-cyan whirlwind blade vortex cyclone tornado with flying sword sparks."),
    ("skill_cleave", "Icons/skill_cleave.png", "1:1", False, "icon",
     f"{STYLE_ICON} RPG active skill icon depicting a colossal molten orange-gold greatsword slamming downward shattering the earth with lava shockwaves."),
    ("acc_belt", "Icons/acc_belt.png", "1:1", True, "icon_nobg",
     f"{STYLE_EQUIP} Ornate medieval dark-gold leather warrior belt with glowing sapphire gem buckle."),
    ("acc_neck", "Icons/acc_neck.png", "1:1", True, "icon_nobg",
     f"{STYLE_EQUIP} Dark fantasy silver-gold pendant amulet necklace with glowing crimson ruby gem."),
    ("acc_ring", "Icons/acc_ring.png", "1:1", True, "icon_nobg",
     f"{STYLE_EQUIP} Ornate heavy dark fantasy signet ring with glowing emerald-gold gemstone."),
    ("acc_ear", "Icons/acc_ear.png", "1:1", True, "icon_nobg",
     f"{STYLE_EQUIP} Ornate gothic dark-gold teardrop earring talisman with glowing violet crystal."),
    ("acc_charm", "Icons/acc_charm.png", "1:1", True, "icon_nobg",
     f"{STYLE_EQUIP} Mystical dark-fantasy ancient rune stone relic emblem glowing with golden arcane sigil."),
]

# 标准化画布与锚点几何配置: (canvas_w, canvas_h, fill_ratio, anchor_x_ratio, anchor_y_from_top_ratio, align_mode)
# align_mode: "center", "bottom", "weapon_hilt", "wing_root", "top_align"
SPECS = {
    "weapon":    (512, 512, 0.86, 0.50, 0.78, "weapon_hilt"),
    "helmet":    (256, 256, 0.82, 0.50, 0.70, "center"),
    "chest":     (256, 256, 0.80, 0.50, 0.50, "center"),
    "shoulder":  (192, 192, 0.80, 0.45, 0.50, "center"),
    "gloves":    (128, 128, 0.78, 0.50, 0.50, "center"),
    "arm":       (128, 128, 0.80, 0.50, 0.20, "center"),
    "boots":     (128, 128, 0.82, 0.48, 0.88, "bottom"),
    "wing":      (384, 384, 0.86, 0.15, 0.52, "wing_root"),
    "enemy":     (512, 512, 0.84, 0.50, 0.90, "bottom"),
    "boss":      (640, 640, 0.88, 0.50, 0.92, "bottom"),
    "icon":      (256, 256, 1.00, 0.50, 0.50, "stretch"),
    "icon_nobg": (256, 256, 0.82, 0.50, 0.50, "center"),
    "bg_far":    (1280, 720, 1.00, 0.50, 0.50, "stretch"),
    "bg_mid":    (1280, 720, 1.00, 0.50, 1.00, "bg_mid"),
    "bg_ground": (1280, 320, 1.00, 0.50, 0.50, "stretch"),
}


def run_vertex_gen(key: str, prompt: str, aspect: str, out_path: Path):
    if out_path.exists() and out_path.stat().st_size > 10000:
        return (key, "cached")
    out_path.parent.mkdir(parents=True, exist_ok=True)
    for attempt in range(1, 6):
        cmd = [
            sys.executable, str(VERTEX_GEN), "image",
            "--prompt", prompt,
            "--output", str(out_path),
            "--model", MODEL,
            "--aspect-ratio", aspect,
        ]
        res = subprocess.run(cmd, capture_output=True, text=True)
        if res.returncode == 0 and out_path.exists() and out_path.stat().st_size > 5000:
            time.sleep(1.2)
            return (key, f"ok(try {attempt})")
        time.sleep(5 * attempt)
    return (key, f"FAIL: {res.stderr[-200:]}")


def trim_alpha_bbox(im: Image.Image, alpha_thresh: int = 24):
    arr = np.array(im.convert("RGBA"))
    mask = arr[:, :, 3] > alpha_thresh
    if not mask.any():
        return (0, 0, im.width, im.height)
    ys, xs = np.where(mask)
    return (int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1)


def align_and_export(src_path: Path, dst_path: Path, spec_type: str):
    im = Image.open(src_path).convert("RGBA")
    cw, ch, fill_ratio, ax, ay, mode = SPECS[spec_type]
    dst_path.parent.mkdir(parents=True, exist_ok=True)

    if mode == "stretch":
        out = im.resize((cw, ch), Image.Resampling.LANCZOS)
        out.save(dst_path)
        return

    if mode == "bg_mid":
        # 裁去顶部纯透明，按宽度铺满、贴底对齐
        x0, y0, x1, y1 = trim_alpha_bbox(im, 20)
        crop = im.crop((0, y0, im.width, y1))
        scale = cw / max(1, crop.width)
        nh = min(ch, max(1, int(round(crop.height * scale))))
        resized = crop.resize((cw, nh), Image.Resampling.LANCZOS)
        canvas = Image.new("RGBA", (cw, ch), (0, 0, 0, 0))
        canvas.paste(resized, (0, ch - nh), resized)
        canvas.save(dst_path)
        return

    x0, y0, x1, y1 = trim_alpha_bbox(im, 28)
    crop = im.crop((x0, y0, x1, y1))
    bw, bh = crop.size

    if mode == "weapon_hilt":
        # 武器：保证高度占画布 fill_ratio，剑底落在 y = ch * 0.90（剑柄握持中心在 y=78% 即 pivot.y=0.22）
        scale = min((cw * 0.78) / bw, (ch * fill_ratio) / bh)
        nw, nh = max(1, int(round(bw * scale))), max(1, int(round(bh * scale)))
        resized = crop.resize((nw, nh), Image.Resampling.LANCZOS)
        canvas = Image.new("RGBA", (cw, ch), (0, 0, 0, 0))
        px = (cw - nw) // 2
        py = int(round(ch * 0.92)) - nh
        py = max(4, min(ch - nh - 4, py))
        canvas.paste(resized, (px, py), resized)
        canvas.save(dst_path)
        return

    if mode == "wing_root":
        # 光翼：左边界锚到 x = cw * 0.12，垂直居中偏上
        scale = min((cw * fill_ratio) / bw, (ch * fill_ratio) / bh)
        nw, nh = max(1, int(round(bw * scale))), max(1, int(round(bh * scale)))
        resized = crop.resize((nw, nh), Image.Resampling.LANCZOS)
        canvas = Image.new("RGBA", (cw, ch), (0, 0, 0, 0))
        px = int(round(cw * 0.12))
        py = int(round(ch * 0.52 - nh * 0.50))
        px = max(0, min(cw - nw, px))
        py = max(0, min(ch - nh, py))
        canvas.paste(resized, (px, py), resized)
        canvas.save(dst_path)
        return

    if mode == "bottom":
        scale = min((cw * fill_ratio) / bw, (ch * fill_ratio) / bh)
        nw, nh = max(1, int(round(bw * scale))), max(1, int(round(bh * scale)))
        resized = crop.resize((nw, nh), Image.Resampling.LANCZOS)
        canvas = Image.new("RGBA", (cw, ch), (0, 0, 0, 0))
        px = int(round(cw * ax - nw * 0.5))
        py = int(round(ch * ay - nh))
        px = max(2, min(cw - nw - 2, px))
        py = max(2, min(ch - nh - 2, py))
        canvas.paste(resized, (px, py), resized)
        canvas.save(dst_path)
        return

    # center
    scale = min((cw * fill_ratio) / bw, (ch * fill_ratio) / bh)
    nw, nh = max(1, int(round(bw * scale))), max(1, int(round(bh * scale)))
    resized = crop.resize((nw, nh), Image.Resampling.LANCZOS)
    canvas = Image.new("RGBA", (cw, ch), (0, 0, 0, 0))
    px = (cw - nw) // 2
    py = (ch - nh) // 2
    canvas.paste(resized, (px, py), resized)
    canvas.save(dst_path)


def build_assemble_preview():
    """把 6 套装备实时拼装到主角底模上，生成 2x3 质检联系图 preview_6sets.png"""
    PREVIEW_DIR.mkdir(parents=True, exist_ok=True)
    cell = 512
    sheet = Image.new("RGBA", (cell * 3, cell * 2), (28, 34, 42, 255))

    def load(rel):
        p = ART_RES / rel
        return Image.open(p).convert("RGBA") if p.exists() else None

    head = load("Hero/hero_head.png")
    body = load("Hero/hero_body.png")
    arm = load("Hero/hero_arm.png")
    leg = load("Hero/hero_leg.png")

    def paste_at(dst, img, cx, cy, scale=1.0, angle=0.0, flip_x=False, pivot=(0.5, 0.5)):
        if img is None:
            return
        w, h = int(img.width * scale), int(img.height * scale)
        im = img.resize((max(1, w), max(1, h)), Image.Resampling.LANCZOS)
        if flip_x:
            im = im.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
        if abs(angle) > 0.01:
            im = im.rotate(angle, expand=True, resample=Image.Resampling.BICUBIC)
        px = int(cx - im.width * pivot[0])
        py = int(cy - im.height * (1.0 - pivot[1]))
        dst.alpha_composite(im, (px, py))

    for t in range(6):
        tile = Image.new("RGBA", (cell, cell), (36, 44, 52, 255))
        cx, cy = 240, 320
        # 翅膀
        if t >= 4:
            wg = load(f"Equip/wing_t{t}.png")
            paste_at(tile, wg, cx - 25, cy - 35, 0.55, 10, True, (0.85, 0.50))
            paste_at(tile, wg, cx + 10, cy - 35, 0.55, -10, False, (0.15, 0.50))
        # 腿+靴
        boot = load(f"Equip/boot_t{t}.png")
        paste_at(tile, leg, cx - 26, cy + 78, 0.55)
        paste_at(tile, leg, cx + 24, cy + 78, 0.55)
        paste_at(tile, boot, cx - 24, cy + 92, 0.58, 0, False, (0.48, 0.12))
        paste_at(tile, boot, cx + 26, cy + 92, 0.58, 0, False, (0.48, 0.12))
        # 后臂+手套+肩
        glv = load(f"Equip/glv_t{t}.png")
        shld = load(f"Equip/shld_t{t}.png") if t >= 1 else None
        paste_at(tile, arm, cx + 42, cy + 8, 0.55, -18)
        paste_at(tile, glv, cx + 52, cy + 28, 0.48)
        paste_at(tile, shld, cx + 44, cy - 16, 0.46)
        # 躯干+胸甲
        chest = load(f"Equip/chest_t{t}.png")
        paste_at(tile, body, cx, cy + 16, 0.52)
        paste_at(tile, chest, cx, cy + 12, 0.54)
        # 头+头盔
        helm = load(f"Equip/helm_t{t}.png") if t >= 1 else None
        paste_at(tile, head, cx + 2, cy - 68, 0.58)
        paste_at(tile, helm, cx + 2, cy - 86, 0.62)
        # 主手+武器+前肩甲
        wp = load(f"Equip/wp_t{t}.png")
        paste_at(tile, arm, cx - 36, cy + 12, 0.55, 22)
        paste_at(tile, wp, cx - 54, cy + 18, 0.62, 48, False, (0.50, 0.22))
        paste_at(tile, glv, cx - 44, cy + 30, 0.50)
        paste_at(tile, shld, cx - 42, cy - 16, 0.54)

        col = t % 3
        row = t // 3
        sheet.paste(tile, (col * cell, row * cell))

    out_preview = PREVIEW_DIR / "preview_6sets.png"
    sheet.save(out_preview)
    print(f"[PREVIEW] saved {out_preview}", flush=True)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--only", default="", help="comma-separated keys")
    ap.add_argument("--skip-gen", action="store_true")
    ap.add_argument("--skip-rembg", action="store_true")
    ap.add_argument("--workers", type=int, default=6)
    ap.add_argument("--rembg-model", default="birefnet-general-lite")
    args = ap.parse_args()

    only_set = set(k.strip() for k in args.only.split(",") if k.strip())
    items = [a for a in ASSETS if not only_set or a[0] in only_set]

    RAW_DIR.mkdir(parents=True, exist_ok=True)
    NOBG_DIR.mkdir(parents=True, exist_ok=True)

    # 1. 并行调用 Vertex AI 生图
    if not args.skip_gen:
        print(f"=== [1/3] Generating {len(items)} images via Vertex ({MODEL}, workers={args.workers}) ===", flush=True)
        failed = []
        with concurrent.futures.ThreadPoolExecutor(max_workers=args.workers) as ex:
            futs = {}
            for key, rel, aspect, need_rembg, spec, prompt in items:
                raw_p = RAW_DIR / f"{key}.png"
                futs[ex.submit(run_vertex_gen, key, prompt, aspect, raw_p)] = key
            done = 0
            for fut in concurrent.futures.as_completed(futs):
                done += 1
                k, status = fut.result()
                print(f"  [{done}/{len(items)}] {k}: {status}", flush=True)
                if status.startswith("FAIL"):
                    failed.append(k)
        if failed:
            print(f"[WARN] Failed keys: {failed}", flush=True)

    # 2. 单 Session 批量 BiRefNet 抠图 (CPUExecutionProvider only!)
    if not args.skip_rembg:
        os.environ["OMP_NUM_THREADS"] = "8"
        need_cut = []
        for key, rel, aspect, need_rembg, spec, prompt in items:
            raw_p = RAW_DIR / f"{key}.png"
            nobg_p = NOBG_DIR / f"{key}.png"
            if need_rembg and raw_p.exists() and (not nobg_p.exists() or nobg_p.stat().st_size < 2000):
                need_cut.append((key, raw_p, nobg_p))
        if need_cut:
            print(f"=== [2/3] Removing background for {len(need_cut)} images ({args.rembg_model}) ===", flush=True)
            from rembg import remove, new_session
            session = new_session(args.rembg_model, providers=["CPUExecutionProvider"])
            for idx, (key, raw_p, nobg_p) in enumerate(need_cut, 1):
                t0 = time.time()
                im = Image.open(raw_p).convert("RGBA")
                out = remove(im, session=session)
                out.save(nobg_p)
                print(f"  [{idx}/{len(need_cut)}] cut {key} ({time.time()-t0:.1f}s)", flush=True)

    # 3. 几何对齐 & 导出到 Unity Resources/Art
    print(f"=== [3/3] Aligning & exporting {len(items)} assets to Unity ===", flush=True)
    ok_cnt = 0
    for key, rel, aspect, need_rembg, spec, prompt in items:
        src = (NOBG_DIR / f"{key}.png") if need_rembg else (RAW_DIR / f"{key}.png")
        if not src.exists():
            print(f"  [SKIP missing] {key}", flush=True)
            continue
        dst = ART_RES / rel
        align_and_export(src, dst, spec)
        ok_cnt += 1
    print(f"Exported {ok_cnt}/{len(items)} assets.", flush=True)

    build_assemble_preview()


if __name__ == "__main__":
    main()
