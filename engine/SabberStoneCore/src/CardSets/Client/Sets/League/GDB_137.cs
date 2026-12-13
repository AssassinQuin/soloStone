using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 明澈圣契（GDB_137，dbf 111644）：3 费的圣骑士普通法术，神圣学派，圣契。卡表文本「抽两张随从牌。如果此牌法力值消耗为（0）点，使他们获得+2/+1。」
    /// 规则出处（Hearthstone Wiki 的 Libram of Clarity 页，2026-12-13 下载原页读过）：卡面「Draw 2 minions. If this costs (0), give
    /// them +2/+1.」；页面的完整标签是「CLASS=5 1546=1 COLLECTIBLE=1 RARITY=1 CARDTYPE=5 COST=3 SPELL_SCHOOL=5」；补丁记录只有一行
    /// 「Patch 31.0.0.210009 (2024-10-29): Added.」。页面没有备注一节。
    /// 抽牌走引擎的按条件抽牌（EffectContext.DrawWhere，同星际研究者 GDB_728）：一张一张抽两张随从牌；牌库里没有随从牌就不抽、不吃疲劳；
    /// 手牌满了抽到的那张被烧掉，烧掉的不加。结算的时刻费用让剩下的法力值是 0（KeywordRules.Finale，同终场），抽到的每张挂 GDB_137e1。
    /// 读法：「抽两张随从牌」是从牌库里随机取，不是从牌库顶翻到随从牌为止。页面没有写；依据是卡页的分类（Put into hand、Random）。
    /// </summary>
    internal static class LibramOfClarity
    {
        internal const string Enchant = "GDB_137e1";

        [LeagueCard("GDB_137", 111644, Version = "a179979c744a")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            FamilyRules.Declare(card, CardFamily.Libram);
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                var ctx = new EffectContext(g, c.Id, s.Id, null, k);
                bool free = KeywordRules.Finale(c);
                for (int i = 0; i < 2; i++)
                {
                    var drawn = ctx.DrawWhere(p => p.Card.Type == CardType.MINION);
                    if (drawn != null && free) ctx.GiveBuff(drawn.Id, Enchant);
                }
            }) };
        }

        // 明澈圣契的附魔（GDB_137e1，dbf 111887）：卡表文本「+2/+1.」
        [LeagueCard("GDB_137e1", 111887, Version = "894eda6d2ccf")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(1)) };
        }
    }
}
