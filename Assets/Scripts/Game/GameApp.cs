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
        bool _heroReel;
        bool _motionStudy;
        bool _skillStudy;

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
            // 相机背景清屏色改为东方水墨宣纸淡雾灰 E8E7DE，与水墨远山天空无缝融为一体
            _cam = PortraitViewport.Init(transform, 4.16f, 1.35f, ArtLib.Hex("E8E7DE"));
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
                StartCoroutine(_skillStudy ? RunSkillStudy() : _motionStudy ? RunMotionStudy() : _heroReel ? RunHeroReel() : RunAutoShots());
        }

        void ParseArgs()
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-shots")
                    _shotsDir = args[i + 1];
                if (args[i] == "-hero-reel" || args[i] == "-motion-study" || args[i] == "-skill-study")
                {
                    _heroReel = true;
                    _motionStudy = args[i] == "-motion-study";
                    _skillStudy = args[i] == "-skill-study";
                    _shotsDir = args[i + 1];
                }
            }
        }

        void Update()
        {
            if (PortraitViewport.ApplyFit())
                _stage?.SyncCameraBase(PortraitViewport.CamBasePos);
            if (_stage == null || _hud == null || _heroReel) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            _stage.Tick(dt);
            _hud.TickHud(dt);
        }

        void LateUpdate()
        {
            PortraitViewport.ApplyFit();
        }

        // 从真实释放事件驱动，不直接摆拍特效。此入口不影响正常战斗。
        IEnumerator RunSkillStudy()
        {
            Directory.CreateDirectory(_shotsDir);
            _sim.DebugEquipFullSet(2);
            _sim.AutoSalvageWorse = true;
            foreach (var sk in _sim.Skills) sk.Unlocked = false;
            for (int take=0; take<3; take++)
            {
                _sim.TriggerBossFight();
                var boss=_sim.Enemies[0];
                boss.X=BattleSim.HeroX+2.3f;
                boss.MaxHp=boss.Hp=100000;
                for (int frame=0; frame<57; frame++)
                {
                    if (frame==19)
                    {
                        var sk=_sim.Skills[take];
                        sk.Unlocked=true;
                        if (!_sim.TryCastSkill(sk.Id,true)) throw new InvalidOperationException("Skill study cast failed: "+sk.Id);
                        sk.Unlocked=false;
                    }
                    for (int i=0;i<2;i++) { _stage.Tick(1f/60f); _hud.TickHud(1f/60f); }
                    if (frame>=16) yield return Capture($"skill_{take}_{frame:D2}.png");
                    else yield return null;
                }
            }
            Application.Quit(0);
        }

        // 固定时钟的角色排练，不推进敌人、不触发命中闪光。不同版本按同一帧比较。
        IEnumerator RunMotionStudy()
        {
            Directory.CreateDirectory(_shotsDir);
            var hero = _stage.Hero;
            var slots = new[] { EquipSlot.Weapon, EquipSlot.Chest, EquipSlot.Shoulder,
                EquipSlot.Helmet, EquipSlot.Gloves, EquipSlot.Boots };
            int[] tiers = { 2, 2, 1, 1, 0, 2 };
            for (int take = 0; take < 3; take++)
            {
                if (take == 1)
                    for (int i = 0; i < slots.Length; i++)
                        hero.ApplySlot(slots[i], _sim.CreatePresetItem(slots[i], Rarity.Rare, 15, tiers[i]), false);
                if (take == 2)
                {
                    _sim.DebugEquipFullSet(4);
                    hero.SyncAllEquipment(_sim.Equipped);
                }
                for (int frame = 0; frame < 96; frame++)
                {
                    if (frame == 30) hero.PlayAnim(HeroAnimState.Attack1);
                    if (frame == 45) hero.PlayAnim(HeroAnimState.Attack2);
                    if (frame == 60) hero.PlayAnim(HeroAnimState.Attack3);
                    float speed = Mathf.Clamp01((28 - frame) / 5f) * 2.65f;
                    for (int i = 0; i < 2; i++) hero.TickVisual(1f / 60f, speed > 0f, speed);
                    yield return Capture($"study_{take}_{frame:D2}.png");
                }
            }
            Application.Quit(0);
        }

        // 可重复的竖屏动作样片：保留真实战场、装备事件和 UI，采样速度不受磁盘写入影响。
        IEnumerator RunHeroReel()
        {
            Directory.CreateDirectory(_shotsDir);
            _sim.AutoEquipBetter = false;
            _sim.AutoSalvageWorse = true;
            for (int frame = 0; frame < 120; frame++)
            {
                if (frame == 12)
                {
                    _sim.EquipDirect(_sim.CreatePresetItem(EquipSlot.Helmet, Rarity.Uncommon, 16, 1));
                    _sim.EquipDirect(_sim.CreatePresetItem(EquipSlot.Chest, Rarity.Rare, 13, 2));
                    _sim.EquipDirect(_sim.CreatePresetItem(EquipSlot.Shoulder, Rarity.Uncommon, 15, 1));
                    _sim.EquipDirect(_sim.CreatePresetItem(EquipSlot.Gloves, Rarity.Common, 41, 0));
                    _sim.EquipDirect(_sim.CreatePresetItem(EquipSlot.Boots, Rarity.Rare, 15, 2));
                    _sim.EquipDirect(_sim.CreatePresetItem(EquipSlot.Weapon, Rarity.Rare, 15, 2));
                }
                for (int tick = 0; tick < 2; tick++)
                {
                    if (_sim.ActiveModalLoot != null) _sim.ConfirmSalvageActive();
                    _stage.Tick(1f / 60f);
                    _hud.TickHud(1f / 60f);
                }
                yield return Capture($"hero_{frame:D3}.png");
            }
            Application.Quit(0);
        }

        IEnumerator RunAutoShots()
        {
            Directory.CreateDirectory(_shotsDir);

            // 01. 开局纯裸身（只装备 1 把初始重剑！）连拍 3 帧检验轻盈慢步频
            yield return WaitSimSeconds(0.15f);
            for (int f = 0; f < 3; f++)
            {
                yield return Capture($"01_naked_run_{f:00}.png");
                yield return WaitSimSeconds(0.11f);
            }

            // 02. 单穿护肩（经真实 EquipDirect Pop 后连拍 3 帧跑步，直观验证护肩随手臂晃动 + 绝不挡头 + 紧张战斗疾行姿！）
            _sim.EquipDirect(_sim.CreatePresetItem(EquipSlot.Shoulder, Rarity.Uncommon, 4, 1));
            yield return WaitSimSeconds(0.45f);
            for (int f = 0; f < 3; f++)
            {
                yield return Capture($"02_only_shoulder_{f:00}.png");
                yield return WaitSimSeconds(0.085f);
            }

            // 03. 叠穿武服胸甲 + 护臂 + 快靴（经真实 EquipDirect Pop 后逐件检查贴合！）
            _sim.EquipDirect(_sim.CreatePresetItem(EquipSlot.Chest, Rarity.Uncommon, 4, 1));
            _sim.EquipDirect(_sim.CreatePresetItem(EquipSlot.Gloves, Rarity.Uncommon, 4, 1));
            _sim.EquipDirect(_sim.CreatePresetItem(EquipSlot.Boots, Rarity.Uncommon, 4, 1));
            yield return WaitSimSeconds(0.45f);
            yield return Capture("03_t1_body_mix.png");

            // 04. 穿 T1 游侠全套（含红抹额！）
            _sim.AutoEquipBetter = true;
            _sim.AutoSalvageWorse = true;
            while (_sim.ActiveModalLoot != null) _sim.ConfirmSalvageActive();
            _sim.DebugEquipFullSet(1);
            yield return WaitSimSeconds(0.45f);
            yield return Capture("04_t1_full.png");

            // 05. 穿 T2 银甲白羽冠全套
            _sim.DebugEquipFullSet(2);
            yield return WaitSimSeconds(0.45f);
            yield return Capture("05_t2_full.png");

            // 06. 穿 T3 玄竹黑斗笠全套
            _sim.DebugEquipFullSet(3);
            yield return WaitSimSeconds(0.45f);
            yield return Capture("06_t3_bamboohat.png");

            // 07. 穿 T4 赤焰炎龙全套（含烈焰剑翼！）
            _sim.DebugEquipFullSet(4);
            yield return WaitSimSeconds(0.45f);
            yield return Capture("07_t4_flame.png");

            // 08. 穿 T5 太古紫金全套（含紫金凤翼！）
            _sim.DebugEquipFullSet(5);
            yield return WaitSimSeconds(0.45f);
            yield return Capture("08_t5_ancient.png");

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
