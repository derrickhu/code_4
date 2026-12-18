using System;

namespace ShadowForge.UI
{
    public enum DrawerKind
    {
        None = 0,
        Sect = 1,         // 宗门（聚灵阵 / 签到 / 图鉴）
        Spirit = 2,       // 剑灵阁
        Martial = 3,      // 武学殿（神技装配 / 流派心法 / 藏经阁）
        Furnace = 4,      // 世界之树（装备掉落概率升级表 / 倒计时加速）
        WorldTree = 4,    // 语义别名：世界之树
        Dungeon = 5,      // 妖窟秘境（4 副本 + 灵脉洞穴）
        Realm = 6,        // 头衔 / 境界渡劫
        Shop = 7,         // 江湖坊市与全 IAA 侠客特权阁
        AutoSettings = 8, // 自动挂机（含魂晶消耗倍数与倍速）
        Guild = 9,        // 仙盟（公会：捐献 / 科技 / 讨伐魔尊 / 仙盟宝阁）
        Arena = 10,       // 演武场（竞技场：段位排位 / 对手列表 / 荣誉兑换）
        BossPreview = 11, // 关卡首领挑战预览弹窗（对标《无尽宝藏》顶部 Boss 弹窗！）
        SoulAltar = 12,   // 魂晶聚灵台（战斗催化倍率快切 / 聚魂直爆 / 纯IAA补给闭环）
        SlotEnhance = 13, // 神兵锻造 · 12 槽全身强化（100% 换装继承 + 共鸣加成，从武学殿剥离归位装备侧）
        Wings = 14        // 灵翼神兵阁（独立活动羽翼背饰 + 限定光武收集全局加成 + 升星 + 0 耗幻化）
    }

    /// <summary>
    /// 全局页面与下半屏轻抽屉唯一路由器：
    /// 保证抽屉之间严格互斥、点击同按钮可收起回主装备区、并维护全局模态阻塞态。
    /// </summary>
    public sealed class PageRouter
    {
        public DrawerKind CurrentDrawer { get; private set; } = DrawerKind.None;
        public bool HasBlockingModal { get; set; }

        public event Action<DrawerKind> OnDrawerChanged;

        public void ToggleDrawer(DrawerKind kind)
        {
            OpenDrawer(CurrentDrawer == kind ? DrawerKind.None : kind);
        }

        public void OpenDrawer(DrawerKind kind)
        {
            if (CurrentDrawer == kind) return;
            CurrentDrawer = kind;
            OnDrawerChanged?.Invoke(CurrentDrawer);
        }

        public void CloseDrawer()
        {
            OpenDrawer(DrawerKind.None);
        }
    }
}
