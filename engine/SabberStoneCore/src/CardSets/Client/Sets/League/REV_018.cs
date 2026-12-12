using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 雷纳索尔王子（REV_018，dbf 79767）：3 费 3/4 中立传说。「你的牌组数量和初始生命值为 40。」
    /// 规则（Hearthstone Wiki 的 Prince Renathal，2026-12-12 查）：效果是被动的，没有战吼——牌表里带他的那名玩家
    /// 开局 40 张牌、40 点初始生命（开局时生效，「作用类似开局生效的效果」）；后来才进对局的雷纳索尔王子
    /// （生成、发现，或开局牌表里没有他的对局里打出）什么都不改。40 张的牌组数量引擎不检查（tracker 第 9 节）。
    /// 「裂魂者阿扎莉娜和雷纳索尔王子不能放进同一副牌」，他也进不了乐队经理的乐队——两条都在
    /// Actions/DeckbuildingRules（Validate、ChangesDeckBuilding）。所以卡上只有「已实现」和「不进旧随机池」，
    /// 没有 Power：40 血在 DeckbuildingRules.ApplyStartingHealth，开局建牌库之后、第一回合之前调一次。
    /// </summary>
    internal static class PrinceRenathal
    {
        [LeagueCard("REV_018", 79767, Version = "3f69b36263af")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }
    }
}
