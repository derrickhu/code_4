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
        public override uint GetVersion() => 2;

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

            bool isTileBg = assetPath.Contains("/Bg/bg_far") || assetPath.Contains("/Bg/bg_ground");
            ti.wrapMode = isTileBg ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;

            var settings = new TextureImporterSettings();
            ti.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = ResolvePivot(assetPath);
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
            if (f.StartsWith("wp_")) return new Vector2(0.50f, 0.22f);      // 剑柄中心握持点
            if (f.StartsWith("helm_") || f == "hero_head") return new Vector2(0.50f, 0.30f);
            if (f.StartsWith("chest_") || f == "hero_body") return new Vector2(0.50f, 0.50f);
            if (f.StartsWith("shld_")) return new Vector2(0.45f, 0.50f);
            if (f.StartsWith("glv_")) return new Vector2(0.50f, 0.50f);
            if (f == "hero_arm") return new Vector2(0.50f, 0.80f);          // 肩关节顶挂点
            if (f.StartsWith("boot_") || f == "hero_leg") return new Vector2(0.48f, 0.12f); // 鞋底接地线
            if (f.StartsWith("wing_")) return new Vector2(0.15f, 0.48f);    // 背部翼根锚点
            if (f.StartsWith("en_")) return new Vector2(0.50f, 0.10f);      // 怪物脚底
            if (f.StartsWith("boss_")) return new Vector2(0.50f, 0.08f);    // Boss 脚底
            if (f == "bg_mid") return new Vector2(0.50f, 0.00f);            // 中景贴地
            return new Vector2(0.50f, 0.50f);
        }

        static float ResolvePpu(string path)
        {
            string f = System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            if (path.Contains("/Bg/")) return 180f;
            if (f.StartsWith("en_") || f.StartsWith("boss_")) return 256f;
            return 256f;
        }
    }
}
