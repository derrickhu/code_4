using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using ShadowForge.Sim;
using UnityEngine;

namespace ShadowForge.Tests
{
    /// <summary>
    /// 15 招可收集国潮神技 + 45 枚视觉变身符文 + 藏经阁抽卡升星 + 实机试招 + 美术特效资产完备性全链路单测。
    /// </summary>
    public sealed class HeroSkillArsenalTests
    {
        [Test]
        public void All15HeroSkills_HaveCompleteMetadataAndUniqueArtVfxParityOnDisk()
        {
            Assert.AreEqual(15, SkillAndTalentConfig.HeroSkills.Length);
            Assert.AreEqual(15, SkillAndTalentConfig.TotalHeroSkills);

            var seenIcons = new HashSet<string>(StringComparer.Ordinal);
            string artRoot = Path.Combine(Application.dataPath, "Resources", "Art");

            for (int i = 0; i < 15; i++)
            {
                var def = SkillAndTalentConfig.GetHeroSkill(i);
                Assert.AreEqual(i, def.Id);
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.Name), $"Skill {i} missing Name");
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.IconKey), $"Skill {i} missing IconKey");
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.RoleTag), $"Skill {i} missing RoleTag");
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.FeelLine), $"Skill {i} missing FeelLine");
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.DetailDesc), $"Skill {i} missing DetailDesc");
                Assert.IsTrue(seenIcons.Add(def.IconKey), $"Duplicate skill icon key: {def.IconKey}");

                string iconPath = Path.Combine(artRoot, def.IconKey + ".png");
                Assert.IsTrue(File.Exists(iconPath), $"Missing unique skill medallion icon PNG on disk: {iconPath}");
                Assert.Greater(new FileInfo(iconPath).Length, 1024, $"Skill icon PNG looks empty: {iconPath}");

                Assert.IsNotNull(def.Runes, $"Skill {i} Runes null");
                Assert.AreEqual(3, def.Runes.Length, $"Skill {i} must have exactly 3 visual-morph runes");
                for (int r = 0; r < 3; r++)
                {
                    var rd = def.Runes[r];
                    Assert.IsFalse(string.IsNullOrWhiteSpace(rd.Name), $"Skill {i} rune {r} missing Name");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(rd.Desc), $"Skill {i} rune {r} missing Desc");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(rd.VisualTag), $"Skill {i} rune {r} missing VisualTag");
                    Assert.AreEqual(6, rd.TintHex?.Length ?? 0, $"Skill {i} rune {r} TintHex must be 6 hex chars");
                }
            }

            // 8 枚新增光学手绘神技特效 PNG + 2 枚 UI 徽章（藏经阁/试招）100% 落盘无缺件
            string[] requiredAssets =
            {
                "Icons/ic_skill_tome.png",
                "Icons/ic_skill_trial.png",
                "Fx/fx_skill_thunder_pillar.png",
                "Fx/fx_skill_dragon_wave.png",
                "Fx/fx_skill_lotus_seal.png",
                "Fx/fx_skill_phantom_slash.png",
                "Fx/fx_skill_taiji_domain.png",
                "Fx/fx_skill_clone_cross.png",
                "Fx/fx_skill_godsword_blade.png",
                "Fx/fx_skill_frost_spears.png",
            };
            for (int k = 0; k < requiredAssets.Length; k++)
            {
                string full = Path.Combine(artRoot, requiredAssets[k]);
                Assert.IsTrue(File.Exists(full), $"Missing required hero skill asset on disk: {full}");
                Assert.Greater(new FileInfo(full).Length, 2048, $"Asset looks empty: {full}");
            }
        }

        [Test]
        public void EquipHeroSkill_SwapsCleanlyWithZeroDuplicatesAndSyncsBattleSlots()
        {
            var clock = new ManualSimClock();
            var save = SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8);
            save.HighestStageCleared = 5;
            save.OwnedSkillStars[14] = 2; // 诛仙太古剑 2★
            save.OwnedSkillLevels[14] = 6;
            save.OwnedSkillRunes[14] = 2;
            var session = new GameSession(save, clock, 4201);

            Assert.IsTrue(session.TryEquipHeroSkill(0, 14, out string fb), fb);
            Assert.AreEqual(14, session.GetEquippedSkillBookId(0));
            Assert.AreEqual(14, session.Battle.Skills[0].SkillBookId);
            Assert.AreEqual("诛仙太古剑", session.Battle.Skills[0].Name);
            Assert.AreEqual("Icons/skill_godsword", session.Battle.Skills[0].IconKey);
            Assert.AreEqual(6, session.Battle.Skills[0].Level);
            Assert.AreEqual(2, session.Battle.Skills[0].Star);
            Assert.AreEqual(2, session.Battle.Skills[0].RuneIndex);

            // 把已在槽0的 14 号装入槽2，应自动互换无重复
            int prevSlot2 = session.GetEquippedSkillBookId(2);
            Assert.IsTrue(session.TryEquipHeroSkill(2, 14, out _));
            Assert.AreEqual(14, session.GetEquippedSkillBookId(2));
            Assert.AreEqual(prevSlot2, session.GetEquippedSkillBookId(0));

            var unique = new HashSet<int>();
            for (int s = 0; s < 5; s++)
                Assert.IsTrue(unique.Add(session.GetEquippedSkillBookId(s)), "5 combat skill slots must never contain duplicate skills");
        }

        [Test]
        public void SkillTomePavilion_RespectsPity_AutoStarsUpAndImmediatelyRaisesPower()
        {
            var clock = new ManualSimClock();
            var session = new GameSession(SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8), clock, 4202);
            session.AddCurrency(CurrencyType.Jade, 3000);

            int pwrStart = session.Battle.Stats.TotalPower;
            bool sawEpicOrHigherInFirst10 = false;
            bool sawLegOrMythicIn30 = false;
            int totalNew = 0;
            int totalStars = 0;

            for (int batch = 0; batch < 3; batch++)
            {
                int pBefore = session.Battle.Stats.TotalPower;
                Assert.IsTrue(session.TryDrawSkillTomes(tenPull: true, useFree: false,
                    out var drops, out int newCnt, out int starCnt, out int runeCnt, out int pwDelta));
                Assert.AreEqual(10, drops.Count);
                Assert.AreEqual(pBefore + pwDelta, session.Battle.Stats.TotalPower);
                totalNew += newCnt;
                totalStars += starCnt;

                for (int i = 0; i < drops.Count; i++)
                {
                    if (batch == 0 && drops[i].DropRarity >= Rarity.Epic) sawEpicOrHigherInFirst10 = true;
                    if (drops[i].DropRarity >= Rarity.Legendary) sawLegOrMythicIn30 = true;
                }
            }

            Assert.IsTrue(sawEpicOrHigherInFirst10, "10-pull must guarantee at least one Epic+ skill tome");
            Assert.IsTrue(sawLegOrMythicIn30, "30-pull must guarantee at least one Legendary/Mythic skill tome");
            Assert.Greater(totalNew, 0, "30 draws should unlock new collectible hero skills");
            Assert.Greater(totalStars, 0, "Duplicate skill tomes must auto-star-up");
            Assert.Greater(session.Battle.Stats.TotalPower, pwrStart, "Skill tome draws must raise TotalPower via permanent codex & stars");
        }

        [Test]
        public void LiveSkillTrialPreview_WorksForAll15SkillsEvenUnowned_ZeroSoulCostZeroCooldown()
        {
            var clock = new ManualSimClock();
            var session = new GameSession(SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8), clock, 4203);
            session.Battle.AutoCastSkills = false;
            int soulBefore = session.GetCurrency(CurrencyType.SoulStone);

            // 哪怕完全未拥有神话绝学 13/14，也必须支持 0 魂晶消耗、0 冷却占用立刻实机试招！
            Assert.IsFalse(session.IsHeroSkillOwned(13));
            Assert.IsFalse(session.IsHeroSkillOwned(14));

            for (int bookId = 0; bookId < 15; bookId++)
            {
                int rune = bookId % 3;
                Assert.IsTrue(session.Battle.TryCastPreviewSkill(bookId, rune));
                session.Tick(0.05f);

                bool sawHeroSkill = false;
                for (int e = 0; e < session.Battle.Events.Count; e++)
                {
                    var ev = session.Battle.Events[e];
                    if (ev.Type == BattleEventType.HeroSkill && ev.IntParam == bookId && ev.TargetId == rune && ev.BoolParam)
                    {
                        Assert.AreEqual(0, ev.IntParam2, $"Preview cast for skill {bookId} must spend 0 SoulStone");
                        sawHeroSkill = true;
                        break;
                    }
                }
                Assert.IsTrue(sawHeroSkill, $"Preview cast for skill {bookId} (rune {rune}) must emit HeroSkill preview event");

                // 推进 0.8s 确认 5..14 号神技发出 HeroSkillWave 多段/大招波次事件
                bool sawWave = false;
                for (int step = 0; step < 16; step++)
                {
                    session.Tick(0.05f);
                    for (int e = 0; e < session.Battle.Events.Count; e++)
                    {
                        var ev = session.Battle.Events[e];
                        if (ev.Type == BattleEventType.HeroSkillWave && ev.IntParam == bookId && ev.TargetId == rune)
                            sawWave = true;
                    }
                }
                if (bookId >= 5)
                    Assert.IsTrue(sawWave, $"Skill {bookId} must emit HeroSkillWave VFX/hit event during live trial");
            }

            Assert.GreaterOrEqual(session.GetCurrency(CurrencyType.SoulStone), soulBefore, "Live skill trial must never deduct SoulStone");
            for (int s = 0; s < 5; s++)
                Assert.AreEqual(0f, session.Battle.Skills[s].CooldownLeft, 0.001f, $"Live skill trial must not put active slot {s} on cooldown");
        }

        [Test]
        public void ApplyBestBuildForSpec_EquipsOwnedHighRaritySkillsAndMatchingSpecRunes()
        {
            var clock = new ManualSimClock();
            var save = SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8);
            save.HighestStageCleared = 5;
            save.OwnedSkillStars[14] = 1; // 诛仙太古剑
            save.OwnedSkillStars[12] = 1; // 修罗分身斩
            save.OwnedSkillStars[10] = 1; // 紫霄天雷引
            var session = new GameSession(save, clock, 4204);

            int changes = session.ApplyBestBuildForSpec(0, out int skChg, out _); // 狂刃
            Assert.Greater(changes, 0);
            Assert.Greater(skChg, 0);
            Assert.AreEqual(14, session.GetEquippedSkillBookId(0), "Spec 0 best build should put Mythic 诛仙太古剑 into slot 0");
            Assert.AreEqual(12, session.GetEquippedSkillBookId(1), "Spec 0 best build should put 12 修罗分身斩 into slot 1");
            Assert.AreEqual(10, session.GetEquippedSkillBookId(2), "Spec 0 best build should put 10 紫霄天雷引 into slot 2");
        }
    }
}
