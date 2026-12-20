using SabberStoneCore.Model.Entities;
using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 砾岩旅伴（WON_090）：「战吼：抽一张过载牌。在本回合中，你不会过载。」
    /// 抽牌走 LeagueDraw.First（牌库里的第一张过载牌）；「不会过载」给英雄挂砾岩荷载（WON_090e）附魔。
    /// 引擎里过载结晶在打牌的当下记进 OverloadOwed、下回合开始才转成 OverloadLocked 真正扣，
    /// 所以砾岩荷载在自己人的下回合开始（TURN_START）把 OverloadLocked 清零——这一刻晶体刚锁上、
    /// 还没被花掉，效果就是「这一回合打的过载牌这局从未过载」。
    /// </summary>
    internal static class PebblyPage
    {
        internal const int DbfId = 102632;
        internal const int EnchantDbfId = 102900;   // WON_090e「Pebbled」
        internal const string EnchantId = "WON_090e";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 5983dd83ba90）。
        [LeagueCard("WON_090", 102632, Version = "5983dd83ba90")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                LeagueDraw.First(c, p => p.Card[GameTag.OVERLOAD] > 0);
                Generic.AddEnchantmentBlock(g, Cards.FromId(EnchantId), (IPlayable)s, c.Hero);
            }) };
        }
    }

    /// <summary>
    /// 砾岩荷载（WON_090e，砾岩旅伴的附魔）：挂上后在自己的下回合开始把锁着的过载结晶清零并自我移除。
    /// </summary>
    internal static class Pebbled
    {
        internal const int DbfId = 102900;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 1401258fa9d2）。
        [LeagueCard("WON_090e", 102900, Version = "1401258fa9d2")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 卡表给这张附魔带了 TAG_ONE_TURN_EFFECT（回合末被引擎整个撤走），可它的活儿在
            // 自己人的下回合开始才算（那时才把欠的过载转成锁着的）：把这个标签清掉，
            // 让附魔活到那一刻，触发完自己 Remove。
            card.Tags[GameTag.TAG_ONE_TURN_EFFECT] = 0;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.TURN_START) {
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        // 两个都清：引擎把 Owed 转成 Locked 的时点可能在这触发之前或之后，清两个总有一个对的。
                        c.OverloadLocked = 0;
                        c.OverloadOwed = 0;
                        ((Model.Entities.Enchantment)s).Remove();
                    })
                }
            };
        }
    }
}
