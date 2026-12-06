"""《刷宝大侠》(code_4) 专用字体子集构建脚本：
扫描 Assets/Scripts、Assets/Tests、tools/liveops 与 cloudfunctions 中的全部非 ASCII 字符 + 常用标点符号，
从思源黑体可变字体（OFL）定型 700/500 两档字重输出至 Assets/Resources/Fonts/，彻底杜绝真机缺字豆腐块。

用法：uv run --with fonttools python3 tools/build_font.py
"""
import pathlib
import re
import shutil

from fontTools import subset
from fontTools.ttLib import TTFont
from fontTools.varLib import instancer

ROOT = pathlib.Path(__file__).resolve().parent.parent
SRC = ROOT.parent / "game_assets" / "code_2" / "fonts"
OUT = ROOT / "Assets" / "Resources" / "Fonts"
LICENSES = ROOT / "LICENSES"

FONTS = [
    ("Heavy.ttf", 700, "Mohuo Heavy"),
    ("Bold.ttf", 500, "Mohuo Bold"),
]

EXTRA = (
    "，。！？、：；「」『』（）【】《》—…·★☆◆◇▲▼◀▶↑↓←→♂♀✦"
    "×÷＋－±％‰✓!?+-"
    "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz"
)

EXTRA_FONTS = [
    ("LilitaOne-Regular.ttf", "Number.ttf", "Mohuo Number", "".join(chr(c) for c in range(0x20, 0x7F)) + "×", "OFL-LilitaOne.txt"),
    ("MaShanZheng-Regular.ttf", "Brush.ttf", "Mohuo Brush", "", "OFL-MaShanZheng.txt"),
]


def collect_chars() -> str:
    chars = set(chr(c) for c in range(0x20, 0x7F))
    chars.update(EXTRA)
    scan_roots = [
        (ROOT / "Assets" / "Scripts", "*.cs"),
        (ROOT / "Assets" / "Tests", "*.cs"),
        (ROOT / "tools" / "liveops", "*.json"),
        (ROOT / "cloudfunctions", "*.json"),
        (ROOT / "cloudfunctions", "*.js"),
    ]
    for base, pattern in scan_roots:
        if not base.exists():
            continue
        for p in base.rglob(pattern):
            try:
                content = p.read_text(encoding="utf-8")
            except Exception:
                continue
            for m in re.finditer(r"[^\x00-\x7F]", content):
                chars.add(m.group(0))
    return "".join(sorted(chars))


def rename(font: TTFont, family: str) -> None:
    ps = family.replace(" ", "")
    for rec in font["name"].names:
        if rec.nameID in (1, 4, 16, 21):
            rec.string = family
        elif rec.nameID in (3, 6, 20):
            rec.string = ps
        elif rec.nameID in (2, 17, 22):
            rec.string = "Regular"


def main() -> None:
    OUT.mkdir(parents=True, exist_ok=True)
    LICENSES.mkdir(exist_ok=True)
    text = collect_chars()
    for dst, weight, family in FONTS:
        vf = TTFont(SRC / "NotoSansSC-VF.ttf")
        font = instancer.instantiateVariableFont(vf, {"wght": weight})
        cmap = font.getBestCmap()
        missing = [c for c in text if ord(c) not in cmap and not c.isspace()]
        opts = subset.Options()
        opts.layout_features = ["*"]
        opts.name_IDs = ["*"]
        opts.name_languages = ["*"]
        opts.notdef_outline = True
        sub = subset.Subsetter(opts)
        sub.populate(text=text)
        sub.subset(font)
        rename(font, family)
        font.save(OUT / dst)
        size = (OUT / dst).stat().st_size // 1024
        print(f"{dst}: {len(text)} 字, {size} KB, 源字库缺字: {''.join(missing) or '无'}")
    shutil.copy(SRC / "OFL-NotoSansSC.txt", LICENSES / "OFL-NotoSansSC.txt")

    for src, dst, family, chars, lic in EXTRA_FONTS:
        font = TTFont(SRC / src)
        want = chars or text
        cmap = font.getBestCmap()
        missing = [c for c in want if ord(c) not in cmap and not c.isspace() and ord(c) > 0x7F]
        opts = subset.Options()
        opts.layout_features = ["*"]
        opts.name_IDs = ["*"]
        opts.name_languages = ["*"]
        opts.notdef_outline = True
        sub = subset.Subsetter(opts)
        sub.populate(text=want)
        sub.subset(font)
        rename(font, family)
        font.save(OUT / dst)
        size = (OUT / dst).stat().st_size // 1024
        print(f"{dst}: {len(want)} 字, {size} KB, 源字库缺字: {len(missing)} 个")
        shutil.copy(SRC / lic, LICENSES / lic)


if __name__ == "__main__":
    main()
