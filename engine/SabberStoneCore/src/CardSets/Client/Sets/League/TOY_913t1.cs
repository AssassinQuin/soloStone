using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 奥达奇战刃（TOY_913t1，dbf 103174）：3 费 2/3 吸血武器，恶魔猎手的初版印刷（品相完美），
    /// 希希集（TOY_913，引擎文件 TOY_913.cs）初版池十一张之一。
    /// 规则出处（Hearthstone Wiki 的 Aldrachi Warblades 页，2026-12-19 下载原页读过）：卡面
    /// 「&lt;b&gt;Lifesteal&lt;/b&gt;」；补丁记录「Patch 17.0.0.44222 (2020-03-26): Added.」「Patch 17.0.0.45310
    /// (2020-04-09): Now has 2 durability (Down from 3).」——3 点耐久是初版值，现代印制版 BT_921 / CORE_BT_921
    /// 是 2 点耐久；费用 3、攻击 2 没动过。
    /// 行为：没有行为可写——吸血在定义行的 685 号标签里（LIFESTEAL=1），引擎的伤害结算自己读它
    /// （英雄攻击的吸血连武器一起判，Hero.HasLifeSteal）。现代兄弟 CORE_BT_921 的引擎文件
    /// （Sets/CORE/DemonHunter/AldrachiWarblades.cs）同样只有登记，一个任务也不挂。
    /// </summary>
    internal static class AldrachiWarblades
    {
        internal const int DbfId = 103174;

        [LeagueCard("TOY_913t1", DbfId, Version = "03f2c76f6156")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }
    }
}
