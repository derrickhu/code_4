using NUnit.Framework;
using ShadowForge.Sim;
using UnityEngine;

namespace ShadowForge.Tests
{
    /// <summary>
    /// v1.0.30 大数中文单位格式化与字体字形防丢失 + 魂晶玩家直觉文案回归门禁：
    /// 1. 严禁出现 >=1 万却丢失「万/亿/兆」单位的显示漏洞；
    /// 2. 向下截断防虚标（如 99,999 必须显示 9.99万，绝不能四舍五入成 10万 误导玩家）；
    /// 3. 字库 Heavy/Bold 必须包含「万 / 亿 / 兆」真实字形，彻底根绝真机缺字；
    /// 4. 魂晶解锁提示与报错文案严禁包含策划黑话/数学公式。
    /// </summary>
    public sealed class BigNumberFormatAndSoulUxTests
    {
        [Test]
        public void T1_FormatCompact_ShowsExactUnder10k_AndCleanChineseUnitsWithFloorTruncation()
        {
            Assert.AreEqual("0", NumberFormat.FormatCompact(0));
            Assert.AreEqual("850", NumberFormat.FormatCompact(850));
            Assert.AreEqual("9999", NumberFormat.FormatCompact(9999));

            // 1万 ~ 9.99万：保留最多2位有效小数且严格向下截断防虚标
            Assert.AreEqual("1万", NumberFormat.FormatCompact(10_000));
            Assert.AreEqual("1.25万", NumberFormat.FormatCompact(12_500));
            Assert.AreEqual("1.2万", NumberFormat.FormatCompact(12_000));
            Assert.AreEqual("9.99万", NumberFormat.FormatCompact(99_999));

            // 10万 ~ 999.9万：保留最多1位有效小数
            Assert.AreEqual("10万", NumberFormat.FormatCompact(100_000));
            Assert.AreEqual("15.6万", NumberFormat.FormatCompact(156_800));
            Assert.AreEqual("999.9万", NumberFormat.FormatCompact(9_999_999));

            // 1000万 ~ 9999万：整数万
            Assert.AreEqual("1000万", NumberFormat.FormatCompact(10_000_000));
            Assert.AreEqual("5670万", NumberFormat.FormatCompact(56_700_000));
            Assert.AreEqual("9999万", NumberFormat.FormatCompact(99_999_999));

            // 亿 / 兆
            Assert.AreEqual("1亿", NumberFormat.FormatCompact(100_000_000));
            Assert.AreEqual("1.28亿", NumberFormat.FormatCompact(128_450_000));
            Assert.AreEqual("12.5亿", NumberFormat.FormatCompact(1_250_000_000L));
            Assert.AreEqual("1.25兆", NumberFormat.FormatCompact(1_250_000_000_000L));

            // 负数对称
            Assert.AreEqual("-1.25万", NumberFormat.FormatCompact(-12_500));
        }

        [Test]
        public void T2_FormatPower_ExactUnder100k_AndUnitsAbove100k()
        {
            Assert.AreEqual("766", NumberFormat.FormatPower(766));
            Assert.AreEqual("45,451", NumberFormat.FormatPower(45_451));
            Assert.AreEqual("99,999", NumberFormat.FormatPower(99_999));
            Assert.AreEqual("10万", NumberFormat.FormatPower(100_000));
            Assert.AreEqual("280.1万", NumberFormat.FormatPower(2_801_420));
            Assert.AreEqual("5670万", NumberFormat.FormatPower(56_700_000));
            Assert.AreEqual("1.25亿", NumberFormat.FormatPower(125_000_000));
        }

        [Test]
        public void T3_SoulUnlockHints_ContainZeroMathFormulasOrDesignerJargon()
        {
            string[] forbidden = { "耗M", "1+M", "选1", "泄洪", "垃圾窗", "催化" };
            var session = new GameSession(null, new ManualSimClock(1760000000L), 909);
            foreach (int tier in SimBalance.SoulCatalystTiers)
            {
                string hint = SimBalance.GetSoulCatalystUnlockHint(tier);
                Assert.IsFalse(string.IsNullOrEmpty(hint));
                foreach (string bad in forbidden)
                    StringAssert.DoesNotContain(bad, hint, $"档位 {tier} 解锁提示不得含数学公式或黑话：{hint}");
            }

            Assert.IsFalse(session.TrySetSoulCatalystMultiplier(10, out string err));
            foreach (string bad in forbidden)
                StringAssert.DoesNotContain(bad, err, $"解锁拦截文案不得含黑话：{err}");
        }

        [Test]
        public void T4_HeavyAndBoldFonts_IncludeChineseUnitGlyphs_WanYiZhao()
        {
            var heavy = Resources.Load<Font>("Fonts/Heavy");
            var bold = Resources.Load<Font>("Fonts/Bold");
            Assert.IsNotNull(heavy, "Resources/Fonts/Heavy 必须存在");
            Assert.IsNotNull(bold, "Resources/Fonts/Bold 必须存在");
            Assert.IsTrue(heavy.HasCharacter('万'), "Heavy.ttf 必须包含「万」字形");
            Assert.IsTrue(heavy.HasCharacter('亿'), "Heavy.ttf 必须包含「亿」字形");
            Assert.IsTrue(heavy.HasCharacter('兆'), "Heavy.ttf 必须包含「兆」字形");
            Assert.IsTrue(bold.HasCharacter('万'), "Bold.ttf 必须包含「万」字形");
            Assert.IsTrue(bold.HasCharacter('亿'), "Bold.ttf 必须包含「亿」字形");
            Assert.IsTrue(bold.HasCharacter('兆'), "Bold.ttf 必须包含「兆」字形");
        }
    }
}
