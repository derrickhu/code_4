using System;
using ShadowForge.Sim;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ShadowForge.UI
{
    public enum UiBtnStyle
    {
        Gold = 0,     // 亮金主行动钮（穿戴/替换/提升/挑战/开启自动）— 深墨字
        Jade = 1,     // 翠玉辅助钮（分解/减少时间/单抽/扫荡）— 亮白墨边字
        Crimson = 2,  // 朱砂高阶行动钮（十连/渡劫/进本/激励视频）— 鎏金墨边字
        Stone = 3     // 古石沉稳钮（已启用/未达成/次要操作）— 深墨或浅米字
    }

    /// <summary>商业级漫画弹性按压反馈（按下顺滑微缩 0.93x，松手弹性回弹 1.0x）。</summary>
    public sealed class UiPressScale : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        Vector3 _baseScale = Vector3.one;
        float _target = 1f;
        float _cur = 1f;
        bool _inited;

        void Awake()
        {
            _baseScale = transform.localScale;
            _inited = true;
        }

        public void OnPointerDown(PointerEventData eventData) => _target = 0.93f;
        public void OnPointerUp(PointerEventData eventData) => _target = 1f;
        public void OnPointerExit(PointerEventData eventData) => _target = 1f;

        void Update()
        {
            if (!_inited) return;
            if (Mathf.Abs(_cur - _target) < 0.002f) return;
            _cur = Mathf.Lerp(_cur, _target, Mathf.Clamp01(Time.unscaledDeltaTime * 24f));
            transform.localScale = _baseScale * _cur;
        }
    }

    /// <summary>
    /// 集中式商业 UI Design Token 与组件工厂（对标《无尽宝藏》《英雄没有闪》v2.0 竖屏大字视觉尺度 × 东方水墨武侠灵魂）：
    /// - 全面使用手绘宣纸羊皮卷、古木标题牌、雕刻石砖分隔条、切痕粗墨漫画按钮、真实滑动开关；
    /// - 竖屏 1080×1920 黄金 5 级字阶：T0(42–48px 标题) / T1(34–40px 主钮) / T2(28–32px 次钮/卡标) / T3(27–30px 正文) / T4(26px 全游硬底线)。
    /// </summary>
    public static class UiTokens
    {
        public const int FontLegalMin = 20;   // 仅限启动页版权/适龄/版本号合规字
        public const int FontMin = 26;        // T4 全游正片 HUD 与局外界面绝对字号硬底线（≥9.4pt 真机零费力）
        public const int FontCaption = 26;    // T4 词条 / 锁标 / 徽章辅助字
        public const int FontBody = 28;       // T3 核心正文 / 属性名值 / 选项行 / 任务文本
        public const int FontSubBtn = 30;     // T2 次级按钮 / 页签 / 卡片标题 / 分组标题
        public const int FontButton = 34;     // T1 标准行动按钮（92–104px 高，2–4 字纯动作词）
        public const int FontCta = 38;        // T1 焦点核心大钮（替换 / 分解 / 立即提升 / 全部开启）
        public const int FontTitle = 44;      // T0 居中弹窗木匾主标题
        public const int FontHero = 48;       // T0 特大焦点数字 / 战力 / 结算大标题

        public const float DrawerHeight = 646f; // 覆盖下半屏装备与任务带，严守上半屏 55%+ 战斗实时视野！
        public const float NavBarHeight = 148f;

        public static readonly Color InkDark = ArtLib.Hex("201711");
        public static readonly Color InkPanel = ArtLib.Hex("2B2018");
        public static readonly Color InkCard = ArtLib.Hex("3E3025");
        public static readonly Color PaperLight = ArtLib.Hex("F2E8D2");
        public static readonly Color PaperWarm = ArtLib.Hex("E3D5B8");
        public static readonly Color PaperMuted = ArtLib.Hex("C7B596");
        public static readonly Color GoldTrim = ArtLib.Hex("DCA842");
        public static readonly Color GoldText = ArtLib.Hex("FFE68C");
        public static readonly Color CrimsonBtn = ArtLib.Hex("B82C2A");
        public static readonly Color JadeGreen = ArtLib.Hex("2F8F64");
        public static readonly Color CyanAccent = ArtLib.Hex("2AD4F2");
        public static readonly Color RedDot = ArtLib.Hex("F02E2E");
        public static readonly Color TextDark = ArtLib.Hex("241A13");
        public static readonly Color TextLight = ArtLib.Hex("FFF9EC");
        public static readonly Color TextSub = ArtLib.Hex("4A3826");

        // 7 阶装备条色（严格匹配 1_20mb.mp4 世界之树爆率条高辨识度色带）
        public static readonly Color[] RarityBarColors =
        {
            ArtLib.Hex("8C8A84"), // 普通 灰
            ArtLib.Hex("4D9E56"), // 精良 绿
            ArtLib.Hex("2C78C4"), // 稀有 蓝
            ArtLib.Hex("8C48C8"), // 史诗 紫
            ArtLib.Hex("DE881C"), // 传说 橙
            ArtLib.Hex("CC3030"), // 神话 红
            ArtLib.Hex("D4AC2E"), // 太古 暗金
        };

        // 7 阶装备格通透发光水彩晕色（配合中心高光 ui_slot_equipped，清透亮丽绝不发灰脏闷！）
        public static readonly Color[] RaritySlotColors =
        {
            ArtLib.Hex("D6CCB8"), // 普通 暖象牙石
            ArtLib.Hex("7FD88A"), // 精良 透翠青玉
            ArtLib.Hex("6BB9F6"), // 稀有 沧澜天蓝
            ArtLib.Hex("BE84F5"), // 史诗 紫霄流光
            ArtLib.Hex("F7AD45"), // 传说 鎏金琥珀
            ArtLib.Hex("F06868"), // 神话 朱砂赤焰
            ArtLib.Hex("FAD85A"), // 太古 帝王辉金
        };

        // 7 阶装备名称在羊皮纸上的高可读深墨色（全面通过 WCAG AA 4.5:1+ 对比度审美红线）
        public static readonly Color[] RarityTextOnPaper =
        {
            ArtLib.Hex("3E372F"),
            ArtLib.Hex("145C2B"),
            ArtLib.Hex("15488A"),
            ArtLib.Hex("5B228A"),
            ArtLib.Hex("9E4104"),
            ArtLib.Hex("9A161D"),
            ArtLib.Hex("7D5104"),
        };

        public static Sprite UiSprite(string key, Sprite fallback = null)
        {
            return ArtLib.LoadUi(key) ?? fallback ?? ArtLib.RoundedBox;
        }

        public static RectTransform MakeRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 sizeDelta)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2((anchorMin.x + anchorMax.x) * 0.5f, (anchorMin.y + anchorMax.y) * 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            return rt;
        }

        public static RectTransform MakeStretch(string name, Transform parent, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            var rt = MakeRect(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        public static Image AddImage(RectTransform rt, Sprite sprite, Color col, bool raycast = false, Image.Type? forceType = null)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = col;
            img.raycastTarget = raycast;
            if (forceType.HasValue)
                img.type = forceType.Value;
            else if (sprite != null && sprite.border.sqrMagnitude > 0.01f)
                img.type = Image.Type.Sliced;
            return img;
        }

        public static Image AddIcon(RectTransform parent, string name, Sprite sp, Vector2 anchor, Vector2 pos, Vector2 size, Color? tint = null)
        {
            var rt = MakeRect(name, parent, anchor, anchor, pos, size);
            var img = AddImage(rt, sp, tint ?? Color.white, false, Image.Type.Simple);
            img.preserveAspect = true;
            return img;
        }

        /// <summary>商业级锐利焦墨描边 + 轻投影（按字号精准分级，彻底告别小字糊成黑团！）。</summary>
        public static void AddCrispOutline(GameObject go, Color col, float dist = 1.6f, bool withDropShadow = true)
        {
            var ol1 = go.AddComponent<Outline>();
            ol1.effectColor = col;
            ol1.effectDistance = new Vector2(dist, -dist);
            if (dist >= 1.85f)
            {
                var ol2 = go.AddComponent<Outline>();
                ol2.effectColor = col;
                ol2.effectDistance = new Vector2(0f, dist);
            }
            if (withDropShadow)
            {
                var sh = go.AddComponent<Shadow>();
                sh.effectColor = new Color(col.r, col.g, col.b, col.a * 0.42f);
                sh.effectDistance = new Vector2(0f, -dist * 1.25f);
            }
        }

        public static Text AddText(RectTransform rt, string content, int fontSize, Color col,
            TextAnchor align = TextAnchor.MiddleCenter, bool outline = false, bool heavy = false, bool useNumberFont = false)
        {
            // uGUI 单节点不允许同时挂载 Image 与 Text（Graphic 互斥），若目标节点已有 Graphic 则自动挂载铺满子节点！
            RectTransform targetRt = rt.GetComponent<Graphic>() != null ? MakeStretch("Label", rt) : rt;
            var t = targetRt.gameObject.AddComponent<Text>();
            // 防护：Number.ttf（LilitaOne）仅含 ASCII 与 ×，凡初始文案含中文/全角字符时自动回退至 FontHeavy，彻底杜绝「万/亿」丢字！
            bool safeNumberFont = useNumberFont && !ContainsNonAsciiUnitOrCjk(content);
            t.font = safeNumberFont ? ArtLib.FontNumber : (heavy ? ArtLib.FontHeavy : ArtLib.FontBold);
            t.text = content;
            t.fontSize = Mathf.Max(FontLegalMin, fontSize);
            t.color = col;
            t.alignment = align;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            if (outline)
            {
                float d = fontSize >= 38 ? 2.45f : (fontSize >= 30 ? 1.85f : 1.45f);
                AddCrispOutline(targetRt.gameObject, new Color(0.10f, 0.06f, 0.04f, 0.94f), d, true);
            }
            return t;
        }

        static bool ContainsNonAsciiUnitOrCjk(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            for (int i = 0; i < s.Length; i++)
            {
                char ch = s[i];
                if (ch > 0x7F && ch != '×') return true;
            }
            return false;
        }

        /// <summary>1_20mb.mp4 招牌手绘切痕厚墨漫画按钮（自带弹性按压缩放 + 规范配色）。</summary>
        public static Button MakeComicButton(RectTransform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size,
            string label, UiBtnStyle style, int fontSize = FontButton, Action onClick = null, bool interactable = true)
        {
            string spKey = style switch
            {
                UiBtnStyle.Gold => "ui_btn_gold",
                UiBtnStyle.Jade => "ui_btn_jade",
                UiBtnStyle.Crimson => "ui_btn_crimson",
                _ => "ui_btn_stone"
            };
            Color txtCol = style == UiBtnStyle.Gold
                ? TextDark
                : (style == UiBtnStyle.Crimson ? GoldText : TextLight);
            bool outline = style != UiBtnStyle.Gold || !interactable;

            var rt = MakeRect(name, parent, anchor, anchor, pos, size);
            var img = AddImage(rt, UiSprite(spKey), interactable ? Color.white : new Color(0.76f, 0.72f, 0.66f, 0.96f), true);
            img.type = Image.Type.Sliced;

            var lblRt = MakeStretch("Label", rt, 10f, 4f, 10f, 6f);
            var txt = AddText(lblRt, label, fontSize, interactable ? txtCol : new Color(0.90f, 0.86f, 0.78f, 0.92f),
                TextAnchor.MiddleCenter, outline, true);
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.lineSpacing = 1.10f;

            var btn = rt.gameObject.AddComponent<Button>();
            btn.interactable = interactable;
            rt.gameObject.AddComponent<UiPressScale>();
            if (onClick != null) btn.onClick.AddListener(() => onClick());
            return btn;
        }

        /// <summary>兼容旧签名的按钮构建器，自动映射到商业漫画切痕按钮！</summary>
        public static Button MakeButton(RectTransform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size,
            string label, Color bgColor, Color textColor, int fontSize = FontButton, Action onClick = null)
        {
            UiBtnStyle style = UiBtnStyle.Stone;
            if (bgColor == CrimsonBtn) style = UiBtnStyle.Crimson;
            else if (bgColor == JadeGreen) style = UiBtnStyle.Jade;
            else if (bgColor == GoldTrim) style = UiBtnStyle.Gold;
            return MakeComicButton(parent, name, anchor, pos, size, label, style, fontSize, onClick);
        }

        /// <summary>真实漫画粗墨滑动开关（对标 ref_00_00_43.png 自动战斗开关）。</summary>
        public static Button MakeToggleSwitch(RectTransform parent, string name, Vector2 anchor, Vector2 pos, bool isOn, Action onToggle)
        {
            var rt = MakeRect(name, parent, anchor, anchor, pos, new Vector2(118f, 56f));
            var track = AddImage(rt, UiSprite("ui_toggle_track"), isOn ? ArtLib.Hex("E5A424") : ArtLib.Hex("594A3D"), true);
            track.type = Image.Type.Sliced;

            var thumbRt = MakeRect("Thumb", rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(isOn ? 29f : -29f, 0f), new Vector2(48f, 48f));
            AddImage(thumbRt, UiSprite("ui_toggle_thumb"), Color.white, false, Image.Type.Simple).preserveAspect = true;

            var btn = rt.gameObject.AddComponent<Button>();
            rt.gameObject.AddComponent<UiPressScale>();
            if (onToggle != null) btn.onClick.AddListener(() => onToggle());
            return btn;
        }

        /// <summary>1_20mb.mp4 招牌朱红微斜手绘「×」关闭印章钮。</summary>
        public static Button MakeCloseSeal(RectTransform parent, Vector2 anchor, Vector2 pos, float size, Action onClose)
        {
            var rt = MakeRect("CloseSeal", parent, anchor, anchor, pos, new Vector2(size, size));
            var img = AddImage(rt, UiSprite("ui_close_x"), Color.white, true, Image.Type.Simple);
            img.preserveAspect = true;
            var btn = rt.gameObject.AddComponent<Button>();
            rt.gameObject.AddComponent<UiPressScale>();
            if (onClose != null) btn.onClick.AddListener(() => onClose());
            return btn;
        }

        /// <summary>雕刻青石砖无缝横饰分隔条（Tiled 模式 1:1 像素重复，绝不拉伸变形！）。</summary>
        public static Image MakeStoneTrim(RectTransform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, float height = 22f)
        {
            var rt = MakeRect(name, parent, anchorMin, anchorMax, pos, new Vector2(0f, height));
            var img = AddImage(rt, UiSprite("ui_stone_trim", ArtLib.WhiteRect), Color.white, false, Image.Type.Tiled);
            img.pixelsPerUnitMultiplier = 1f;
            return img;
        }

        /// <summary>商业级彩色亮芯描边徽章胶囊（外层 ui_bar_frame 保持纯白焦墨边 + 内层满亮染色 ui_bar_fill，绝不发黑变脏！）。</summary>
        public static RectTransform MakeColoredPill(RectTransform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size,
            Color fillColor, string label, int fontSize = FontCaption)
        {
            var rt = MakeRect(name, parent, anchor, anchor, pos, size);
            AddImage(rt, UiSprite("ui_bar_frame"), Color.white);
            var fill = MakeStretch("Fill", rt, 3f, 3f, 3f, 3f);
            AddImage(fill, UiSprite("ui_bar_fill", ArtLib.WhiteRect), fillColor, false, Image.Type.Sliced);
            AddText(rt, label, fontSize, Color.white, TextAnchor.MiddleCenter, true, true);
            return rt;
        }

        /// <summary>商业级白金镶边光泽红点（startActive=true 用于条件创建的瞬时红点，避免默认隐藏）。</summary>
        public static Image MakeRedDot(RectTransform parent, Vector2 offset, float size = 28f, bool startActive = false)
        {
            var rt = MakeRect("RedDot", parent, new Vector2(1f, 1f), new Vector2(1f, 1f), offset, new Vector2(size, size));
            var img = AddImage(rt, UiSprite("ui_red_dot", ArtLib.CircleSoft), Color.white, false, Image.Type.Simple);
            img.preserveAspect = true;
            img.gameObject.SetActive(startActive);
            return img;
        }

        /// <summary>各货币对应手绘图标资源键。</summary>
        public static string CurrencyIconKey(CurrencyType c)
        {
            switch (c)
            {
                case CurrencyType.Jade: return "ic_jade";
                case CurrencyType.Gold: return "ic_gold";
                case CurrencyType.ArcaneDust: return "ic_dust";
                case CurrencyType.SoulStone: return "ic_soul";
                case CurrencyType.TalentScroll: return "ic_scroll";
                case CurrencyType.EnhanceStone: return "ic_enhance_iron";
                case CurrencyType.SummonTicket: return "ic_summon_ticket";
                case CurrencyType.DungeonTicket: return "ic_dungeon_ticket";
                case CurrencyType.SpeedupTicket: return "ic_hourglass";
                default: return "ic_soul";
            }
        }

        /// <summary>
        /// 全游统一大数中文单位格式化（委托至 ShadowForge.Sim.NumberFormat，保证 >=1万 必带清晰中文单位「万 / 亿 / 兆」）。
        /// 注意：所有承接此输出的 Text 必须使用含中文单位字形的 FontHeavy/FontBold，严禁使用纯 ASCII 的 FontNumber！
        /// </summary>
        public static string FormatCompactNum(int n) => NumberFormat.FormatCompact(n);
        public static string FormatCompactNum(long n) => NumberFormat.FormatCompact(n);

        /// <summary>战力大数格式化：10万以下精确千分位，10万起带清晰中文单位（如 38万、280.1万、1.25亿）。</summary>
        public static string FormatPowerNum(long n) => NumberFormat.FormatPower(n);
    }
}
