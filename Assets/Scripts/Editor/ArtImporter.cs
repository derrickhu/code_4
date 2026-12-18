using System;
using UnityEditor;
using UnityEngine;

namespace ShadowForge.EditorTools
{
    /// <summary>
    /// 美术资产自动导入契约：
    /// 1. 微信小游戏一律 ASTC 4x4 原尺寸质量 100（绝不降分辨率换包体）。
    /// 2. 自动按装备部位 / 怪物 / 背景写入精准归一化 Sprite.pivot，实现 AI 出图零人工调锚点。
    /// </summary>
    public sealed class ArtImporter : AssetPostprocessor
    {
        public override uint GetVersion() => 19;

        void OnPreprocessAudio()
        {
            if (!assetPath.Contains("/Resources/Sfx/")) return;
            var ai = (AudioImporter)assetImporter;
            string f = System.IO.Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            bool isBgm = f.StartsWith("bgm_");
            bool isVoice = f.StartsWith("vo_");
            bool isCrispUi = f == "click" || f.StartsWith("loot") || f == "soul_summon" || f == "unlock";

            ai.forceToMono = !isBgm;
            ai.loadInBackground = isBgm;
            var s = ai.defaultSampleSettings;
            s.loadType = isBgm ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = isBgm ? 0.38f : (isVoice ? 0.62f : 0.72f);
            s.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
            s.sampleRateOverride = isBgm ? 32000u : (isVoice ? 24000u : (isCrispUi ? 44100u : 22050u));
            ai.defaultSampleSettings = s;
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("/Resources/Art/") && !assetPath.Contains("/ArtCdn/"))
                return;

            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.maxTextureSize = 2048;

            bool isTileBg = assetPath.Contains("/Bg/bg_far") || assetPath.Contains("/Bg/bg_ground") || assetPath.Contains("ui_stone_trim");
            ti.wrapMode = isTileBg ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;

            var settings = new TextureImporterSettings();
            ti.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = ResolvePivot(assetPath);
            settings.spriteBorder = ResolveBorder(assetPath);
            ti.SetTextureSettings(settings);

            // 统一像素单位：256px = 1.0 世界单位（武器 512px = 2.0 单位，比例极其直观可控）
            ti.spritePixelsPerUnit = ResolvePpu(assetPath);

            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "WeixinMiniGame",
                overridden = true,
                maxTextureSize = 2048,
                format = TextureImporterFormat.ASTC_4x4,
                textureCompression = TextureImporterCompression.CompressedHQ,
                compressionQuality = 100,
            });
        }

        static Vector2 ResolvePivot(string path)
        {
            string f = System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            if (f.StartsWith("wp_")) return new Vector2(0.50f, 0.165f);     // 缠绳剑柄正中握持点（贴紧护手下方！）
            if (f == "hero_head" || f == "hero_head_helm_base") return new Vector2(0.687f, 0.12f);        // 精确脖颈中心（抵消高马尾向左偏移，头绝不前探！）
            if (f.StartsWith("helm_")) return new Vector2(0.50f, 0.30f);
            if (f.StartsWith("chest_") || f == "hero_body" || f == "hero_shorts" || f == "hero_pelvis_waist")
                return new Vector2(0.50f, 0.50f);
            if (f.StartsWith("shld_") && (f.EndsWith("_near") || f.EndsWith("_far")))
                return new Vector2(0.50f, 0.72f);                           // 独立双侧活动肩甲：精准锁在肩球关节圆心，100% 跟手臂旋转！
            if (f.StartsWith("shld_")) return new Vector2(0.50f, 0.50f);    // 云肩护心片 / UI 图标居中对齐
            if (f.StartsWith("glv_")) return new Vector2(0.50f, 0.50f);
            if (f == "hero_uarm" || f == "hero_farm" || f == "hero_thigh" || f == "hero_shin" || f == "hero_shortleg" || f == "hero_arm")
                return new Vector2(0.50f, 0.82f);                           // 2-Bone IK 上关节旋转枢轴（含动态裤腿！）
            if (f == "hero_foot") return new Vector2(0.38f, 0.32f);         // 裸足脚踝关节中心（与小腿末端 0 误差锁死！）
            if (f.StartsWith("boot_") || f == "hero_leg") return new Vector2(0.42f, 0.28f); // 快靴脚踝关节中心（与小腿同轴转动！）
            if (f.StartsWith("wing_")) return new Vector2(0.15f, 0.48f);    // 背部翼根锚点
            if (path.Contains("/Enemies/Parts/"))
            {
                if (ShadowForge.EnemyRigCatalog.PartPivots.TryGetValue(f, out var rigPivot))
                    return rigPivot;
            }
            if (f.StartsWith("en_")) return new Vector2(0.50f, 0.10f);      // 怪物脚底
            if (f.StartsWith("dg_crystal_")) return new Vector2(0.50f, 0.12f); // 红晶矿洞巨矿脉底座贴地
            if (f.StartsWith("dg_mirror_")) return new Vector2(0.50f, 0.11f);  // 演武剑台玄影剑宗双靴精准贴地
            if (f.StartsWith("boss_arena_") || f.StartsWith("dungeon_")) return new Vector2(0.50f, 0.16f); // 首领妖域与秘境战斗底图：底边石台精准锚定 GroundY
            if (f.StartsWith("boss_")) return new Vector2(0.50f, 0.08f);    // Boss 脚底
            if (f == "bg_mid") return new Vector2(0.50f, 0.00f);            // 中景贴地
            if (f.StartsWith("fx_earth_cleave_")) return new Vector2(0.14f, 0.01f); // 裂地重斩底边紧贴草皮、左端对齐剑落点
            if (f == "fx_cleave_fissure") return new Vector2(0.10f, 0.50f);         // 横向熔岩地缝左端对齐剑落点向右撕裂
            if (f == "fx_boss_magma_pillar") return new Vector2(0.50f, 0.06f);      // 熔岩裂地爆柱底端贴地冲天喷发
            return new Vector2(0.50f, 0.50f);
        }

        static Vector4 ResolveBorder(string path)
        {
            if (!path.Contains("/UI/")) return Vector4.zero;
            string f = System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            if (f == "ui_parchment_panel") return new Vector4(60f, 60f, 60f, 60f);
            if (f == "ui_parchment_card") return new Vector4(30f, 30f, 30f, 30f);
            if (f == "ui_wood_header") return new Vector4(28f, 20f, 28f, 20f);
            if (f.StartsWith("ui_btn_")) return new Vector4(54f, 28f, 54f, 28f);
            if (f.StartsWith("ui_slot_tier_")) return new Vector4(36f, 36f, 36f, 36f);
            if (f == "ui_slot_empty" || f == "ui_slot_equipped" || f == "ui_slot_frame") return new Vector4(22f, 22f, 22f, 22f);
            if (f == "ui_bar_frame") return new Vector4(18f, 12f, 18f, 12f);
            if (f == "ui_bar_fill") return new Vector4(12f, 8f, 12f, 8f);
            if (f == "ui_power_streak") return new Vector4(48f, 12f, 48f, 12f);
            if (f == "ui_skill_belt_bg") return new Vector4(24f, 20f, 24f, 20f);
            if (f == "ui_parchment_gear_bg") return new Vector4(24f, 20f, 24f, 20f);
            if (f == "ui_quest_strip_bg") return new Vector4(24f, 18f, 24f, 18f);
            if (f == "ui_dock_bg") return new Vector4(24f, 20f, 24f, 20f);
            if (f == "ui_quest_ribbon" || f == "ui_quest_ribbon_ready") return new Vector4(24f, 18f, 24f, 18f);
            if (f == "ui_res_ribbon") return new Vector4(28f, 12f, 38f, 12f);
            if (f == "ui_toggle_track") return new Vector4(28f, 12f, 28f, 12f);
            if (f.StartsWith("ui_tab_hex_")) return new Vector4(34f, 14f, 34f, 14f);
            if (f == "ui_plaque_wood") return new Vector4(42f, 24f, 42f, 24f);
            if (f == "ui_discount_ribbon") return new Vector4(32f, 12f, 32f, 12f);
            return Vector4.zero;
        }

        static float ResolvePpu(string path)
        {
            string f = System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            if (path.Contains("/UI/")) return 100f;
            if (path.Contains("/Bg/")) return 180f;
            if (f.StartsWith("en_") || f.StartsWith("boss_")) return 256f;
            return 256f;
        }
    }
}
