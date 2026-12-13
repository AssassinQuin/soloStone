using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 坑道虫（SC_015，dbf 113576）：3 费的多职业普通法术（MULTIPLE_CLASSES 8453），异虫。卡表文本「抽两张异虫牌。它们法力值消耗减少（1）点。」
    /// 规则出处（Hearthstone Wiki 的 Nydus Worm 页，2026-12-13 下载原页读过）：卡面「Draw two Zerg cards. They cost (1) less.」；页面的
    /// 完整标签是「COST=3 ZERG=1 COLLECTIBLE=1 RARITY=1 CARDTYPE=5 1724=1 MINI_SET=1 MULTIPLE_CLASSES=8453」；补丁记录只有一行
    /// 「Patch 31.4.0.214839 (2025-01-21): Added.」。页面没有备注一节。
    /// 抽牌走引擎的按条件抽牌（EffectContext.DrawWhere，同星际研究者 GDB_728）：一张一张抽两张；牌库里没有异虫牌就不抽、不吃疲劳；
    /// 手牌满了抽到的那张被烧掉，烧掉的不减费。抽到的每张挂 SC_015e，费用减 1。
    /// 读法一：「抽两张异虫牌」是从牌库里随机取，不是从牌库顶翻到异虫牌为止。页面没有写；依据是卡页的分类（Put into hand、Random）。
    /// 读法二：卡表里 SC_015e 的文本是「Gives your hero +2 Attack this turn if played this turn.」，卡面和卡页都没有这一条，
    /// 这里没有做，记在 tracker 第 9 节等负责人核。
    /// </summary>
    internal static class NydusWorm
    {
        internal const string Enchant = "SC_015e";

        [LeagueCard("SC_015", 113576, Version = "f58ac69ae921")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            FamilyRules.Declare(card, CardFamily.Zerg);
            card.Power = new Power { PowerTask = EffectContext.Task(ctx => {
                for (int i = 0; i < 2; i++)
                {
                    var drawn = ctx.DrawWhere(p => FamilyRules.Is(p, CardFamily.Zerg));
                    if (drawn != null) ctx.RunLegacy(new AddEnchantmentTask(Enchant, EntityType.TARGET), drawn.Id);
                }
                return TaskState.COMPLETE;
            }) };
        }

        // 坑道虫的附魔（SC_015e，dbf 116952，卡表里叫 Nydus Network）：抽到的异虫牌费用减 1。
        [LeagueCard("SC_015e", 116952, Version = "fa3d2106a561")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(1)) };
        }
    }
}
