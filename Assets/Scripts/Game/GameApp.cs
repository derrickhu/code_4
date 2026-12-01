using System;
using System.Collections;
using System.IO;
using ShadowForge.Sim;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ShadowForge
{
    /// <summary>
    /// ShadowForge 第一期核心 Demo 自动入口：
    /// - 空场景 Play 即自动初始化正交相机、1080×1920 竖屏 Canvas、战斗舞台、主角换装骨架与全套 HUD。
    /// - 命令行传入 `-shots <dir>` 时自动运行视觉巡检剧本，连拍 5 张关键节点高清竖屏截图（T0开局 / T2换装对比卡 / T4熔岩旋风斩 / T5虚空光翼打20管血Boss）供真机级质检。
    /// </summary>
    public sealed class GameApp : MonoBehaviour
    {
        public static GameApp I { get; private set; }

        Camera _cam;
        BattleSim _sim;
        BattleStageView _stage;
        BattleHudView _hud;
        string _shotsDir;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (I != null) return;
            var go = new GameObject("GameApp");
            DontDestroyOnLoad(go);
            I = go.AddComponent<GameApp>();
        }

        void Awake()
        {
            Application.targetFrameRate = 60;
            Application.runInBackground = true;
            Input.multiTouchEnabled = false;
            ParseArgs();

            // 统一走手机竖屏标准（9:16 居中 Pillarbox + 全面屏安全区自适应，水平世界半宽 4.16 对应 9:16 orthoSize=7.4）
            _cam = PortraitViewport.Init(transform, 4.16f, 1.35f, ArtLib.Hex("1D241C"));
            ProceduralSfx.Init(gameObject);

            _sim = new BattleSim(202612);
            var stageGo = new GameObject("BattleStage");
            stageGo.transform.SetParent(transform, false);
            _stage = stageGo.AddComponent<BattleStageView>();
            _stage.Init(_sim, _cam, PortraitViewport.FloatLayer);

            var hudGo = new GameObject("BattleHud");
            hudGo.transform.SetParent(transform, false);
            _hud = hudGo.AddComponent<BattleHudView>();
            _hud.Init(_sim, _stage, PortraitViewport.PhoneRoot);
            _stage.BindHudCallbacks(_hud.GetSlotScreenPos, _hud.TriggerSlotPulse);

            if (!string.IsNullOrEmpty(_shotsDir))
                StartCoroutine(RunAutoShots());
        }

        void ParseArgs()
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-shots")
                    _shotsDir = args[i + 1];
            }
        }

        void Update()
        {
            if (PortraitViewport.ApplyFit())
                _stage?.SyncCameraBase(PortraitViewport.CamBasePos);
            if (_stage == null || _hud == null) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            _stage.Tick(dt);
            _hud.TickHud(dt);
        }

        void LateUpdate()
        {
            PortraitViewport.ApplyFit();
        }

        IEnumerator RunAutoShots()
        {
            Directory.CreateDirectory(_shotsDir);
            // 0. 复现用户截图同款混搭装备（T2胸甲+T2护肩+T1头盔+T1大剑+T0战靴），连续抓拍 8 帧跑步 2-Bone IK 特写！
            _sim.EquipDirect(_sim.CreatePresetItem(EquipSlot.Helmet, Rarity.Uncommon, 6, 1));
            _sim.EquipDirect(_sim.CreatePresetItem(EquipSlot.Chest, Rarity.Rare, 6, 2));
            _sim.EquipDirect(_sim.CreatePresetItem(EquipSlot.Shoulder, Rarity.Rare, 6, 2));
            _sim.EquipDirect(_sim.CreatePresetItem(EquipSlot.Weapon, Rarity.Rare, 6, 1));
            yield return WaitSimSeconds(0.55f); // 等换装圣光散去，看最清晰的角色本体！
            for (int f = 0; f < 8; f++)
            {
                yield return Capture($"walk_{f:00}.png");
                yield return WaitSimSeconds(0.055f);
            }

            // 1. 等主角接战进入攻击，切 T2 圣殿钢骑等换装光柱散去，再连续抓拍 8 帧挥剑斩击全过程
            while (_sim.Phase != BattlePhase.Fighting) yield return null;
            _sim.DebugEquipFullSet(2);
            yield return WaitSimSeconds(0.55f);
            for (int f = 0; f < 8; f++)
            {
                yield return Capture($"atk_{f:00}.png");
                yield return WaitSimSeconds(0.055f);
            }

            // 2. 切 T4 熔岩战神释放 3 层旋风风暴环
            _sim.DebugEquipFullSet(4);
            _sim.TryCastSkill(SkillId.Whirlwind, true);
            yield return WaitSimSeconds(0.28f);
            yield return Capture("03_t4_lava_whirlwind.png");

            // 3. 切 T5 虚空神话挑战 Boss + 裂地重斩
            _sim.AutoEquipBetter = true;
            _sim.AutoSalvageWorse = true;
            while (_sim.ActiveModalLoot != null) _sim.ConfirmSalvageActive();
            _sim.DebugEquipFullSet(5);
            _sim.TriggerBossFight();
            yield return WaitSimSeconds(0.75f);
            _sim.TryCastSkill(SkillId.EarthCleave, true);
            yield return WaitSimSeconds(0.28f);
            yield return Capture("04_t5_void_boss_cleave.png");

            Debug.Log("[GameApp] Auto shots finished: " + _shotsDir);
            Application.Quit(0);
        }

        IEnumerator WaitSimSeconds(float sec)
        {
            float elapsed = 0f;
            while (elapsed < sec)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        IEnumerator Capture(string fileName)
        {
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(_shotsDir, fileName);
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            if (tex != null)
            {
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Destroy(tex);
                Debug.Log("[GameApp] Saved shot: " + path);
            }
            yield return null;
        }
    }
}
