using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using ShadowForge.Sim;
using UnityEngine;

namespace ShadowForge.Tests
{
    /// <summary>
    /// v1.0.40 零死按钮 / 抽卡跳过即时生效 / 微信胶囊安全区 / 技能升级战力强感知回归测试：
    /// 1. 静态全仓门禁：扫描 Assets/Scripts 下全部 AddComponent&lt;Button&gt;()，杜绝「UiTokens.AddImage 默认 raycast=false 导致按钮 100% 点不动」回归；
    /// 2. 抽卡跳过门禁：校验九霄唤灵 SkipBtn 始终在 SpotlightLayer 之上、避让微信胶囊（>=148px）且调用 SkipImmediately()；
    /// 3. 微信安全区门禁：校验 PortraitViewport 在非全面屏（9:16 / iPad / 开发者工具）亦计算胶囊安全区，杜绝顶栏/跳过钮被微信胶囊遮死；
    /// 4. 技能升级强感知门禁：校验 TryUpgradeSkill 立即提升 TotalPower 且 0 误差匹配 PreviewSkillUpgradePowerDelta，未解锁技能禁改符文与升级。
    /// </summary>
    public sealed class UiRaycastAndGachaSkipTests
    {
        static string ScriptsRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "Scripts"));

        [Test]
        public void AllManualButtons_MustHaveExplicitRaycastTargetGraphic()
        {
            Assert.IsTrue(Directory.Exists(ScriptsRoot), $"Scripts directory not found: {ScriptsRoot}");
            var csFiles = Directory.GetFiles(ScriptsRoot, "*.cs", SearchOption.AllDirectories);
            var failures = new List<string>();
            int checkedCount = 0;

            var btnRegex = new Regex(@"(\w+)\.(?:gameObject\.)?AddComponent<Button>\s*\(");

            foreach (var file in csFiles)
            {
                var rel = file.Replace(ScriptsRoot + Path.DirectorySeparatorChar, "");
                var lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    var m = btnRegex.Match(lines[i]);
                    if (!m.Success) continue;
                    checkedCount++;
                    string varName = m.Groups[1].Value;

                    // 查找按钮根节点声明行（最多向上回溯 80 行，兼容高密度卡片构建）
                    int start = Math.Max(0, i - 80);
                    var declRegex = new Regex($@"\b(?:var|RectTransform|GameObject|Image)\s+{Regex.Escape(varName)}\s*=");
                    for (int k = i - 1; k >= start; k--)
                    {
                        if (declRegex.IsMatch(lines[k]))
                        {
                            start = k;
                            break;
                        }
                    }

                    int end = Math.Min(lines.Length, i + 12);
                    var childVars = new HashSet<string>(StringComparer.Ordinal) { varName };
                    var childRegex = new Regex($@"(?:var|RectTransform)\s+(\w+)\s*=\s*UiTokens\.Make(?:Rect|Stretch)\([^;]*,\s*{Regex.Escape(varName)}\b");
                    for (int k = start; k < end; k++)
                    {
                        var cm = childRegex.Match(lines[k]);
                        if (cm.Success) childVars.Add(cm.Groups[1].Value);
                    }

                    bool hasRaycast = false;
                    for (int k = start; k < end && !hasRaycast; k++)
                    {
                        string joined = lines[k];
                        if (k + 1 < end) joined += " " + lines[k + 1];
                        if (k + 2 < end) joined += " " + lines[k + 2];

                        // 特例：SpiritGachaCeremonyView 通过 Find("SpotDim") / PopulateTieredSpiritCard 持有已设 raycast=true 的子图
                        if (rel.EndsWith("SpiritGachaCeremonyView.cs", StringComparison.Ordinal)
                            && (lines[k].Contains("Find(\"SpotDim\")") || lines[k].Contains("PopulateTieredSpiritCard(") || lines[k].Contains("SpotDim")))
                        {
                            hasRaycast = true;
                            break;
                        }

                        // 特例：BattleHudView.Layout.cs 中 BuildCurrencyRibbon 使用 onClick != null 作为 raycast 实参
                        if (joined.Contains("AddImage(") && joined.Contains(varName) && joined.Contains("onClick != null"))
                        {
                            hasRaycast = true;
                            break;
                        }

                        foreach (var v in childVars)
                        {
                            if (Regex.IsMatch(joined, $@"AddImage\([^;]*\b{Regex.Escape(v)}\b[^;]*,\s*true\b")
                                || Regex.IsMatch(lines[k], $@"\b{Regex.Escape(v)}\.(?:gameObject\.)?AddComponent<Image>")
                                || Regex.IsMatch(lines[k], $@"\b{Regex.Escape(v)}\b.*raycastTarget\s*=\s*true"))
                            {
                                hasRaycast = true;
                                break;
                            }
                        }
                    }

                    if (!hasRaycast)
                        failures.Add($"{rel}:{i + 1} (var={varName}) -> {lines[i].Trim()}");
                }
            }

            Assert.GreaterOrEqual(checkedCount, 50, "Expected to audit at least 50 AddComponent<Button>() call sites");
            Assert.IsEmpty(failures,
                "Found Button(s) with ZERO raycastTarget=true Graphic (100% unclickable!):\n" + string.Join("\n", failures));
        }

        [Test]
        public void GachaSkipAndPortraitViewport_SafeOrderAndCapsuleGuardPresent()
        {
            string gachaPath = Path.Combine(ScriptsRoot, "Game", "UI", "SpiritGachaCeremonyView.cs");
            string gachaSrc = File.ReadAllText(gachaPath);

            Assert.IsTrue(gachaSrc.Contains("SkipImmediately()"),
                "SkipBtn must invoke SkipImmediately() for 0ms instant skip");
            Assert.IsTrue(gachaSrc.Contains("if (interactiveClose && _skipBtnGo != null && _skipBtnGo.activeSelf)")
                          && gachaSrc.Contains("_skipBtnGo.transform.SetAsLastSibling();"),
                "BuildSpotlightContent must restore _skipBtnGo above _spotlightLayer so Spotlight Dim never blocks SkipBtn");
            Assert.IsTrue(gachaSrc.Contains("Mathf.Max(148f, topSafe + 24f)"),
                "SkipBtn must stay below WeChat system capsule (>= 148px from top)");

            string vpPath = Path.Combine(ScriptsRoot, "Game", "PortraitViewport.cs");
            string vpSrc = File.ReadAllText(vpPath);
            int safeHelperCalls = Regex.Matches(vpSrc, @"ComputeSafeInsetsDesignPx\(").Count;
            Assert.GreaterOrEqual(safeHelperCalls, 3,
                "PortraitViewport must call ComputeSafeInsetsDesignPx in BOTH !tall and tall paths (1 def + 2 calls)");

            string martialPath = Path.Combine(ScriptsRoot, "Game", "UI", "MetaDrawerHost.Martial.cs");
            string martialSrc = File.ReadAllText(martialPath);
            Assert.IsTrue(martialSrc.Contains("if (_session.Profile.SkipEngravingAnim)"),
                "SkipEngravingAnim checkbox must actually control whether engraving skips the popup modal");
        }

        [Test]
        public void UpgradeSkill_ImmediatelyIncreasesTotalPowerAndMatchesPreview()
        {
            var clock = new ManualSimClock();
            var session = new GameSession(SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8), clock, 4001);
            session.AddCurrency(CurrencyType.TalentScroll, 30);

            // 技能 0（破空焰斩）默认 Lv.1 即解锁
            Assert.IsTrue(session.IsSkillUnlocked(SkillId.HeavySlash));
            int pwrBefore = session.Battle.Stats.TotalPower;
            int predicted = session.PreviewSkillUpgradePowerDelta(SkillId.HeavySlash);
            Assert.Greater(predicted, 0, "Upgrading an active skill must show a positive combat power preview");
            Assert.AreEqual(pwrBefore, session.Battle.Stats.TotalPower, "PreviewSkillUpgradePowerDelta must be side-effect free");

            Assert.IsTrue(session.TryUpgradeSkill(SkillId.HeavySlash));
            Assert.AreEqual(pwrBefore + predicted, session.Battle.Stats.TotalPower,
                "Actual TotalPower gain after TryUpgradeSkill must exactly match PreviewSkillUpgradePowerDelta");
            Assert.AreEqual(2, session.Profile.SkillLevels[(int)SkillId.HeavySlash]);

            // 技能 4（万剑归宗）初始未解锁：禁止越权消耗残卷升级
            Assert.IsFalse(session.IsSkillUnlocked(SkillId.SwordRain));
            Assert.IsFalse(session.TryUpgradeSkill(SkillId.SwordRain), "Locked skill must not be upgradeable");
        }
    }
}
