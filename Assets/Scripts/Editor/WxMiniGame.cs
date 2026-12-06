using System;
using System.IO;
using System.Reflection;
using ShadowForge.Platform;
using UnityEditor;
using UnityEngine;

namespace ShadowForge.EditorTools
{
    /// <summary>
    /// 《刷宝大侠》（gameKey = mohuo）微信小游戏一键导出工具：
    /// 命令行：-buildTarget WeixinMiniGame -executeMethod ShadowForge.EditorTools.WxMiniGame.Export
    /// 产物位于 wechat-minigame/minigame/，首包走 CDN 不压缩 (.bin.txt)，不破坏任何美术质量。
    /// </summary>
    public static class WxMiniGame
    {
        const string ConfigPath = "Assets/WX-WASM-SDK-V2/Editor/MiniGameConfig.asset";

        [MenuItem("ShadowForge/导出微信小游戏 (WeChat MiniGame)")]
        public static void Export()
        {
            int code = 1;
            try
            {
                ActivateWeChat();
                EnsureConfig();
                EnsureAlwaysIncludedShaders();
                ComposeLoadingCover(skipGameJs: true);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                Debug.Log($"[微信] 开始转换（AppID={CloudConfig.WechatAppId}，CDN={CloudConfig.AssetCdn}），首次编 WASM 需数分钟。");
                object result = Invoke("WeChatWASM.WXConvertCore", "DoExport", new object[] { true });
                bool ok = result != null && result.ToString() == "SUCCEED";
                Debug.Log("[微信] 转换结果：" + (result ?? "未找到 WeChatWASM.WXConvertCore"));
                bool exported = ok && Directory.Exists(Path.Combine(ProjectRoot, "wechat-minigame", "minigame"));
                if (exported)
                {
                    CleanResidualDataPackage();
                    CopyWxAssets();
                    ComposeLoadingCover(skipGameJs: false);
                }
                code = exported && CheckGameJs() ? 0 : 1;
            }
            catch (Exception e)
            {
                Debug.LogError("[微信] 转换失败：" + e);
            }
            if (Application.isBatchMode)
                EditorApplication.Exit(code);
        }

        static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        static void EnsureConfig()
        {
            var config = AssetDatabase.LoadAssetAtPath<ScriptableObject>(ConfigPath);
            if (config == null)
                throw new Exception("缺少 " + ConfigPath);
            var so = new SerializedObject(config);
            Set(so, "ProjectConf.projectName", CloudConfig.GameKey);
            Set(so, "ProjectConf.Appid", CloudConfig.WechatAppId);
            Set(so, "ProjectConf.CDN", CloudConfig.AssetCdn);
            Set(so, "ProjectConf.relativeDST", "wechat-minigame");
            Set(so, "ProjectConf.DST", Path.Combine(ProjectRoot, "wechat-minigame"));
            // 0 = 首包走 CDN，确保代码包严守微信 30MB 限制且不降美术贴图分辨率
            Set(so, "ProjectConf.assetLoadType", 0);
            Set(so, "ProjectConf.compressDataPackage", false);
            Set(so, "ProjectConf.Orientation", 0);
            // 仅显示游戏自有 Loading 封面，禁止引擎优化弹窗与自动提前撤封面造成黑屏闪烁
            Set(so, "ProjectConf.HideAfterCallMain", false);
            Set(so, "CompileOptions.showMonitorSuggestModal", false);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
        }

        /// <summary>确保 Assets/Resources/Shaders/ 下全部自定义着色器登记至 GraphicsSettings.m_AlwaysIncludedShaders，杜绝微信 WebGL 裁丢变粉或隐形！</summary>
        public static void EnsureAlwaysIncludedShaders()
        {
            var gfxAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (gfxAssets == null || gfxAssets.Length == 0) return;
            var so = new SerializedObject(gfxAssets[0]);
            var arr = so.FindProperty("m_AlwaysIncludedShaders");
            if (arr == null || !arr.isArray) return;

            var existing = new System.Collections.Generic.HashSet<UnityEngine.Object>();
            for (int i = 0; i < arr.arraySize; i++)
            {
                var obj = arr.GetArrayElementAtIndex(i).objectReferenceValue;
                if (obj != null) existing.Add(obj);
            }

            string[] guids = AssetDatabase.FindAssets("t:Shader", new[] { "Assets/Resources/Shaders" });
            int added = 0;
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                var sh = AssetDatabase.LoadAssetAtPath<Shader>(path);
                if (sh != null && !existing.Contains(sh))
                {
                    int idx = arr.arraySize;
                    arr.InsertArrayElementAtIndex(idx);
                    arr.GetArrayElementAtIndex(idx).objectReferenceValue = sh;
                    existing.Add(sh);
                    added++;
                }
            }
            if (added > 0)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
                Debug.Log($"[微信] 已登记 {added} 个自定义 Shader 至 GraphicsSettings.m_AlwaysIncludedShaders 防裁剪");
            }
        }

        static void CleanResidualDataPackage()
        {
            string miniDir = Path.Combine(ProjectRoot, "wechat-minigame", "minigame");
            string dataPkgDir = Path.Combine(miniDir, "data-package");
            if (Directory.Exists(dataPkgDir))
                Directory.Delete(dataPkgDir, true);

            string gameJsonPath = Path.Combine(miniDir, "game.json");
            if (!File.Exists(gameJsonPath)) return;
            string raw = File.ReadAllText(gameJsonPath);
            if (!raw.Contains("data-package")) return;
            // 首包走 CDN 时移除空的 data-package 声明，防止微信重复计入 30MB 代码包配额
            raw = System.Text.RegularExpressions.Regex.Replace(
                raw,
                @"\s*\{[^{}]*""name""\s*:\s*""data-package""[^{}]*\}\s*,?",
                "");
            raw = System.Text.RegularExpressions.Regex.Replace(raw, @",\s*\]", "]");
            File.WriteAllText(gameJsonPath, raw);
            Debug.Log("[微信] 已清理 game.json 中残留的 data-package 声明");
        }

        static void CopyWxAssets()
        {
            string dstDir = Path.Combine(ProjectRoot, "wechat-minigame", "minigame", "images");
            Directory.CreateDirectory(dstDir);
            string shareSrc = Path.Combine(ProjectRoot, "tools", "wx_assets", "share_card.jpg");
            if (File.Exists(shareSrc))
            {
                string dst = Path.Combine(dstDir, "share_card.jpg");
                File.Copy(shareSrc, dst, true);
                Debug.Log("[微信] 已拷贝 5:4 分享图至 " + dst);
            }
        }

        static string ResolveStudioCompositor()
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string envRoot = Environment.GetEnvironmentVariable("DEV_SKILL_ROOT");
            var candidates = new[]
            {
                string.IsNullOrEmpty(envRoot) ? "" : Path.Combine(envRoot, "skills", "10-dev", "02-engine", "minigame-ui-ux", "scripts", "compose_loading_cover.py"),
                Path.Combine(home, ".gemini", "config", "plugins", "game-skills", "skills", "minigame-ui-ux", "scripts", "compose_loading_cover.py"),
                Path.Combine(home, ".cursor", "skills", "minigame-ui-ux", "scripts", "compose_loading_cover.py"),
                Path.GetFullPath(Path.Combine(ProjectRoot, "..", "game-skills", "skills", "10-dev", "02-engine", "minigame-ui-ux", "scripts", "compose_loading_cover.py")),
            };
            foreach (var c in candidates)
            {
                if (!string.IsNullOrEmpty(c) && File.Exists(c)) return c;
            }
            throw new FileNotFoundException("未找到工作室统一 Loading 封面合成器 compose_loading_cover.py");
        }

        static void ComposeLoadingCover(bool skipGameJs)
        {
            string cfgPath = Path.Combine(ProjectRoot, "loading-cover.json");
            if (!File.Exists(cfgPath))
                throw new FileNotFoundException("缺少统一 Loading 配置文件: " + cfgPath);

            string script = ResolveStudioCompositor();
            string py = File.Exists("/usr/bin/python3") ? "/usr/bin/python3" : "python3";
            string args = $"\"{script}\" --config \"{cfgPath}\" --base-dir \"{ProjectRoot}\"" + (skipGameJs ? " --skip-game-js" : "");
            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = py,
                Arguments = args,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            using (var proc = System.Diagnostics.Process.Start(psi))
            {
                string stdout = proc.StandardOutput.ReadToEnd();
                string stderr = proc.StandardError.ReadToEnd();
                proc.WaitForExit();
                if (!string.IsNullOrWhiteSpace(stdout))
                    Debug.Log("[微信-Loading] " + stdout.Trim());
                if (proc.ExitCode != 0)
                    throw new Exception($"统一 Loading 封面合成失败 (exit {proc.ExitCode}): {stderr}");
            }
            // 同步镜像至 tools/wx_assets/background.jpg，供视觉审计与双封面一致性门禁单一真源校验
            string wxBg = Path.Combine(ProjectRoot, "wechat-minigame", "minigame", "images", "background.jpg");
            string mirrorDir = Path.Combine(ProjectRoot, "tools", "wx_assets");
            if (!skipGameJs && File.Exists(wxBg))
            {
                Directory.CreateDirectory(mirrorDir);
                File.Copy(wxBg, Path.Combine(mirrorDir, "background.jpg"), true);
            }
        }

        static bool CheckGameJs()
        {
            string root = Path.Combine(ProjectRoot, "wechat-minigame");
            string gameJsPath = Path.Combine(root, "minigame", "game.js");
            string gameJsonPath = Path.Combine(root, "minigame", "game.json");
            if (!File.Exists(gameJsPath) || !File.Exists(gameJsonPath))
            {
                Debug.LogError("[微信] 缺少 game.js 或 game.json");
                return false;
            }

            string js = File.ReadAllText(gameJsPath);
            string gameJson = File.ReadAllText(gameJsonPath);
            bool sub = js.Contains("loadDataPackageFromSubpackage: true");
            bool raw = js.Contains("compressDataPackage: false");
            bool cdn = js.Contains(CloudConfig.AssetCdn);
            bool unifiedCover = js.Contains("designWidth: 720")
                && js.Contains("designHeight: 1280")
                && js.Contains("scaleMode.noBorder")
                && js.Contains("hideAfterCallmain: false");
            bool declared = gameJson.Contains("data-package");
            bool folder = Directory.Exists(Path.Combine(root, "minigame", "data-package"));

            string dataFile = "";
            long dataBytes = 0;
            string webglDir = Path.Combine(root, "webgl");
            if (Directory.Exists(webglDir))
            {
                foreach (var file in Directory.GetFiles(webglDir, "*.webgl.data.unityweb.bin.txt"))
                {
                    var info = new FileInfo(file);
                    if (info.Length > dataBytes)
                    {
                        dataBytes = info.Length;
                        dataFile = info.Name;
                    }
                }
            }

            long miniBytes = DirSize(Path.Combine(root, "minigame"));
            Debug.Log($"[微信] 校验完成：minigame代码包={miniBytes / 1048576f:0.00}MB，首包走CDN={!sub}，不压缩={raw}，资源CDN={cdn}，统一Loading对齐={unifiedCover}，首包文件={dataFile}（{dataBytes / 1048576f:0.00}MB）");
            if (miniBytes > 30L * 1024 * 1024)
                Debug.LogWarning("[微信] minigame 代码包超过 30MB 告警（不视为导出失败，请核查大资源是否移入 CDN）");
            if (sub) Debug.LogError("[微信] 首包仍在代码分包里。");
            if (declared || folder) Debug.LogError("[微信] minigame 里残留 data-package 目录。");
            if (dataFile.Length == 0) Debug.LogError("[微信] webgl 目录缺少 .bin.txt 首包文件。");
            if (!cdn) Debug.LogError("[微信] game.js 未写入资源 CDN 地址。");
            if (!unifiedCover) Debug.LogError("[微信] game.js 未对齐工作室统一 v2.0 Loading 封面规范（需 720×1280 + noBorder + hideAfterCallmain: false）。");
            return cdn && raw && !sub && !declared && !folder && unifiedCover && dataFile.Length > 0;
        }

        static long DirSize(string dir)
        {
            if (!Directory.Exists(dir)) return 0;
            long total = 0;
            foreach (var f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                total += new FileInfo(f).Length;
            return total;
        }

        static void ActivateWeChat()
        {
            try
            {
                var group = (BuildTargetGroup)Enum.Parse(typeof(BuildTargetGroup), "MiniGame");
                var target = (BuildTarget)Enum.Parse(typeof(BuildTarget), "WeixinMiniGame");
                if (EditorUserBuildSettings.activeBuildTarget != target)
                    EditorUserBuildSettings.SwitchActiveBuildTarget(group, target);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[微信] 切换 MiniGame 平台失败：" + e.Message);
            }

            var settings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (settings != null && settings.Length > 0)
            {
                var so = new SerializedObject(settings[0]);
                var sub = so.FindProperty("activeSubplatform");
                if (sub != null)
                {
                    sub.intValue = 1;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                var tpl = so.FindProperty("weixinMiniGameTemplate");
                string localTpl = Path.Combine(ProjectRoot, "Packages", "com.qq.weixin.minigame", "WebGLTemplates", "WXTemplate2022TJ");
                if (tpl != null && Directory.Exists(localTpl))
                {
                    tpl.stringValue = "PATH:" + localTpl;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            PlayerSettings.productName = "srpg";
            PlayerSettings.companyName = "Luckygua";
        }

        static object Invoke(string typeName, string method, object[] args)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                var t = asm.GetType(typeName);
                if (t == null) continue;
                var m = t.GetMethod(method, BindingFlags.Public | BindingFlags.Static);
                if (m == null) continue;
                return m.Invoke(null, args);
            }
            return null;
        }

        static void Set(SerializedObject so, string path, object value)
        {
            var parts = path.Split('.');
            var p = so.FindProperty(parts[0]);
            for (int i = 1; i < parts.Length && p != null; i++)
                p = p.FindPropertyRelative(parts[i]);
            if (p == null) return;
            if (value is string s) p.stringValue = s;
            else if (value is int n) p.intValue = n;
            else if (value is bool b) p.boolValue = b;
        }
    }
}
