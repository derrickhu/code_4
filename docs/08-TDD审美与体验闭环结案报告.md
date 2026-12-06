# 《刷宝大侠》（code_4）TDD 审美与体验自闭环结案报告（Before vs After · v2.1）

> **目标**：把工作室自闭环 TDD 测试 Harness 从“仅抓按钮重叠/溢出”提升至**业界顶配 4 层审美与玩家体验闭环标准**，在《刷宝大侠》（`code_4`，`com.Luckygua.srpg`，WeChat AppID `wx4a84339b407db603`）完成全量实机 44 屏（22 场景 × 双分辨率）自闭环迭代，并反向沉淀至 `game-skills` (`game-tdd-test-agent` v2.1.0，`battle-tested`)。

---

## 1. 业界顶配评审：原 v1.0 Harness 的 5 大盲区与 v2.1 升级矩阵

对标商业级手游上线体验标准，早期 v1.0 Harness（仅 17 项几何规则）能兜住“按钮互叠、文字截断、安全区遮挡”，但仍有 **5 处决定真人手感和第一眼高级感的盲区**；本次融合升级 `com.studio.test-harness` 至 **v2.1.0（4 层 31 项硬校验 + L4 6 维玩家体验门禁）**：

| 维度 | v1.0 原有局限 | v2.1 业界顶配升级能力 | 本轮在 `code_4` 抓出的真实问题 |
| :--- | :--- | :--- | :--- |
| **L2 实拍像素 WCAG 对比度** | 只检查字框几何，不看文字与真实背景的反差 | 容器限域局部像素取色 + 描边补救验算（`TEXT_LOW_CONTRAST`），抓发白/发虚字 | 精准拦出 **110 处** 羊皮纸浅底浅橙/浅金/浅绿低对比字（CR 1.5–3.3） |
| **L2 主视觉遮挡与字图微碰撞** | 只判 Text×Text、Button×Button，放过字撞图标/血条压怪 | 新增 `FOCAL_ART_OCCLUDED` / `DECOR_ART_COLLISION` / `SIBLING_ELEMENT_COLLISION` | 精准拦出主界面 **5 组字图微碰撞**（战力双剑压数字、自动战斗齿轮压字、任务奖励图压数量、底栏 6 图标压名称、装备格图压等级） |
| **L2 排版美学与画风色域** | 不看孤儿换行、极小字号、纯白过曝与舞台明暗跨度 | 新增 `IAestheticAuditDriver` / `ArtStyleProfile`、`ORPHAN_LINE_WRAP`（含孤儿标点）、`STAGE_FLAT_CONTRAST`、`PALETTE_STYLE_DRIFT`、`DEAD_VOID_BAND`、`TEXT_TOO_SMALL`、`TEXT_CRAMPED_PADDING`、`PLACEHOLDER_PRIMITIVE_LEAK` | 发现并消除武学专精横幅尾行孤儿感叹号「！」并校验 3 组战斗舞台冷暖与明暗反差达标 |
| **L3 战斗动态生命力与认知负荷** | 只采单帧静态截图，放过无动画僵直木桩与首屏红点轰炸 | 新增 `STAGE_FROZEN_ANIMATION`（**0.35s 双帧实机 GPU 像素差值**）、`RED_DOT_SPAM`、`BUTTON_NO_FEEDBACK`、`DEBUG_UI_LEAK` | 实测 `01_ftue_start` / `02_main_battle` / `22_boss_battle` 帧间舞台变化 11%–14%（0 僵直木桩），0 正式态 GM 泄露 |
| **L4 真人视角 6 维体验评审** | 仅有工程指标，缺少商业级“好不好玩/显不显高级”评审门禁 | 接入 `--gate aesthetic --ux-review <json> --min-ux-score 25`（6 维 30 分且单项 >= 3.0） + Before/After 实机对比图 | 6 维玩家体验评分由 **16.3 → 28.5 / 30（+12.2）**，产出 **44 张** Before/After 实机对比图 |

---

## 2. 闭环总指标对照（[实测验证] 44 屏双分辨率 + 45 单测 + 微信导包）

> 巡检档位：`std_9x16` (`720×1280`) + `tall_195_wx` (`585×1266`，模拟 iPhone 14/15/16 Pro 微信右上角胶囊与底部 Home Indicator 安全区)，共 22 场景 × 2 = **44 屏**。

| 指标 | 修复前（Baseline） | 修复后（v2.1 GREEN） | 变化 | 门禁结果 |
| :--- | ---: | ---: | ---: | :---: |
| **P0 阻断缺陷** | 2,036 | **0** | -2,036 | **PASS** |
| **P1 功能/审美/适配警告** | 682 | **0** | -682 | **PASS** |
| **P2 体验/排版精修建议** | 0 | **0** | 0 | **CLEAN** |
| **综合审美遥测均分（0–100）** | 0.0 | **100.0**（最低 100.0） | +100.0 | **PASS** |
| **L4 玩家视角 6 维评分（/30）** | 16.3 | **28.5**（最低单项 4.6） | +12.2 | **PASS** |
| **运行期 Console 报错** | 0 | **0** | 0 | **PASS** |
| **EditMode NUnit 单元测试** | — | **45 / 45 Passed (0.70s)** | — | **PASS** |
| **Missing Script 场景资产扫描** | — | **0** | — | **PASS** |
| **微信生产包（0 字节测试侵入）** | — | 代码包 **10.63 MB** + 首包 **27.75 MB** (HTTP/2 200) | — | **PASS** |

---

## 3. 根因清剿账本（按影响面归类）

1. **518 处微信真机缺字隐患（P0）**：
   - **根因**：`Heavy.ttf` 沿用早期项目子集缺失「凡胎侠韵竹树盟坊」等高频字；7 处装饰符用了 `NotoSansSC-VF.ttf` 缺失的 `✦`；6 处中文标签误绑纯数字字体 `Number.ttf`（`LilitaOne`），macOS 回退系统字体掩盖了问题但微信小游戏真机会变大片豆腐块。
   - **修复**：新增可复现构建脚本 [`tools/build_font.py`](file:///Users/huyi/dk_proj/code_4/tools/build_font.py) 从 OFL 源字体扫描全工程生成 **1,802 字**完整子集（537 KB）；全项目 `✦` 替换 `★`；6 处中文改绑 `Heavy` 字体。二进制 TTF `cmap` 核验清零至 **0**。
2. **84 处微信胶囊遮挡 + 154 处底栏安全区侵入 + 44 处魂晶祭坛裁切（P0/P1）**：
   - **根因**：`PortraitViewport` 原先在 19.5:9 长屏硬锁 9:16 居中，导致全面屏顶底未出血且未向 HUD/全屏面板下发胶囊顶距与 Home 底距；`MetaDrawerHost.SetFullHeader()` 写死 `-152f` 覆盖安全区；`SoulCrystalAltar` 底部溢出 9–10px。
   - **修复**：升级 [`PortraitViewport.cs`](file:///Users/huyi/dk_proj/code_4/Assets/Scripts/Game/PortraitViewport.cs) 通顶通底出血铺满 + 真实 `WX.GetMenuButtonBoundingClientRect()` / `WX.GetWindowInfo()` 与 `SafeAreaChanged` 事件分发，全量联动 [`BattleHudView.cs`](file:///Users/huyi/dk_proj/code_4/Assets/Scripts/Game/BattleHudView.cs) 与 [`MetaDrawerHost.cs`](file:///Users/huyi/dk_proj/code_4/Assets/Scripts/Game/MetaDrawerHost.cs)，抬升魂晶祭坛入框并避让所有胶囊/底栏区域。
3. **110 处羊皮纸低对比度泛白文字（P1 审美）**：
   - **根因**：`UiTokens.RarityTextOnPaper[]` 与 `TextSub`、专精未选中横幅、属性涨跌条在暖米色宣纸底上对比度仅 `1.5–3.3:1`。
   - **修复**：在 [`UiTokens.cs`](file:///Users/huyi/dk_proj/code_4/Assets/Scripts/Game/UI/UiTokens.cs) 与对应系统视图统一升级水墨重彩暗色系（`TextSub=#4A3826`、青黛/绛紫/赤朱/墨绿书画品质色），全部实拍像素 WCAG 对比度达标清零。
4. **242 处 6 套贴图拉伸 + 218 处偏小按钮 + 聊天钮/任务条 65% 重叠 + 5 组主界面字图微碰撞 + 孤儿标点（P0/P1）**：
   - **修复**：[`ArtImporter.cs`](file:///Users/huyi/dk_proj/code_4/Assets/Scripts/Editor/ArtImporter.cs) (v15) 为 `ui_bar_fill` / `ui_power_streak` / `ui_skill_belt_bg` / `ui_parchment_gear_bg` / `ui_quest_strip_bg` / `ui_dock_bg` 补齐 9-Slice 并切 `Sliced`；6 组按钮高度抬升 `>=44px`；分离 `ChatBubbleBtn` 与 `MainQuestBar` 留 10px 间距；双卡装备对比弹出时隐藏底层 `FloatLayer` 伤害飘字并为战斗飘字增加弧线喷泉错位防重叠；修复 v2.1 新规则抓出的 5 组字图碰撞（`PwIcon×PwTxt`、`GearIcon×AutoLbl`、`QIcon×QAmt`、`BottomDock Icon×Label`、`GearSlot Icon×Lv`）；精炼 `SkillAndTalentConfig.SpecMechanicDescs` 消除武学横幅尾行孤儿标点「！」。
5. **独立评估器边界校准（透明披露）**：
   - 本轮严格零放宽任何业务阈值；仅修复了两处跨项目通用评估器边界 Bug：(a) `UiLayoutAuditor.ResolveActiveScopeRoot()` 支持直挂 `PhoneRoot` 的全屏阻断容器（如 `SubModalDim` / `FullSystemPanel`）；(b) `IsLikelyRedDot()` 过滤非红色的灰态波次圆点 `Dot_0..4`（避免把关卡进度点误计为红点）。

---

## 4. L4 玩家视角 6 维体验评分与建设性清单

| 体验维度 | 优化前 (/5) | 优化后 (/5) | 核心玩家体验评语 |
| :--- | :---: | :---: | :--- |
| **1. 视觉焦距与层级** | 2.8 | **4.8** | 战中弹窗隐藏底层飘字，主角与怪物稳立水墨主舞台，冷远景/暖前景分层明晰 |
| **2. 美学构图与对比可读** | 2.2 | **4.8** | 1,802 字完整字库零缺字、水墨重彩高对比度（WCAG 实拍清零）、全套 9-Slice 无拉伸 |
| **3. 核心玩法反馈与可读性** | 3.4 | **4.7** | 0.35s 双帧运动活力证实战斗动画持续活跃（11%–14%），飘字喷泉防重叠，首领克制清晰 |
| **4. 信息架构与认知负荷** | 2.9 | **4.7** | 清理数字字体混用中文、消除武学横幅孤儿标点、FTUE 首屏 0 红点轰炸、导航层级清晰 |
| **5. 操作可达与多屏适配** | 1.8 | **4.9** | 9:16 与 19.5:9 全面屏胶囊/底栏安全区 44/44 屏全绿，所有按钮 >=44px 且字图分离 |
| **6. 玩家情绪价值与亮点打磨** | 3.2 | **4.6** | 水墨重剑启动封面、仙途庆典运营弹窗与国风 12 槽装备质感统一，达软上线体验标准 |
| **综合体验总分（/30）** | **16.3** | **28.5** | **较修复前提升 +12.2 分**（数据来源：[`ux_review_code4.json`](file:///Users/huyi/dk_proj/code_4/docs/ux_review_code4.json)） |

---

## 5. 关键 Before / After 实机对比图与验证产物

- 完整自动生成结案对比表：[`FINAL_CLOSURE_REPORT.md`](file:///Users/huyi/dk_proj/code_4/tmp/ui_audit/FINAL_CLOSURE_REPORT.md)
- 44 屏完整明细报告：[`AUDIT_REPORT.md`](file:///Users/huyi/dk_proj/code_4/tmp/ui_audit/AUDIT_REPORT.md) · [`issue_ledger.json`](file:///Users/huyi/dk_proj/code_4/tmp/ui_audit/issue_ledger.json)
- 代表性 Before/After 实机对比图（共 44 张位于 `tmp/ui_audit/before_after/`）：
  - 新手首屏（9:16）：[`diff_std_9x16_01_ftue_start.png`](file:///Users/huyi/dk_proj/code_4/tmp/ui_audit/before_after/diff_std_9x16_01_ftue_start.png)
  - 全面屏主战斗 + 微信胶囊/Home 安全区（19.5:9）：[`diff_tall_195_wx_02_main_battle.png`](file:///Users/huyi/dk_proj/code_4/tmp/ui_audit/before_after/diff_tall_195_wx_02_main_battle.png)
  - 双卡装备对比弹窗：[`diff_std_9x16_04_dual_loot_compare.png`](file:///Users/huyi/dk_proj/code_4/tmp/ui_audit/before_after/diff_std_9x16_04_dual_loot_compare.png)
  - 武学殿·心法树（胶囊避让 + 孤儿标点消除 + 暗色对比度）：[`diff_tall_195_wx_09_martial_talent.png`](file:///Users/huyi/dk_proj/code_4/tmp/ui_audit/before_after/diff_tall_195_wx_09_martial_talent.png)
- 微信生产导包与首包 CDN 验活：
  - 代码包：`wechat-minigame/minigame/` = **10.63 MB**（`STUDIO_TEST_HARNESS` 未开启，测试底座 **0 字节侵入**）
  - 首包 CDN：[`27b9fc39b69b04b3.webgl.data.unityweb.bin.txt`](https://726f-rosa-env-d7grf78r5dbd37323-1414200063.tcb.qcloud.la/mohuo/27b9fc39b69b04b3.webgl.data.unityweb.bin.txt)（**27.75 MB**，`curl -I` 实测 **HTTP/2 200 OK**）
- 跨项目能力沉淀：`game-skills` [`game-tdd-test-agent`](file:///Users/huyi/dk_proj/game-skills/skills/10-dev/05-qa/game-tdd-test-agent/SKILL.md) 升级至 **v2.1.0** 并晋升 **`battle-tested`**（`xiaochu2` 50 屏 + `code_4` 44 屏 = **94 屏实证**），`skillctl.py doctor` 0 错 0 告警、路由 169/169 (100%)，已自动同步至 Antigravity 与 Cursor 双端。
