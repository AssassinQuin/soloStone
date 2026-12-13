using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 无界空宇（GDB_142，dbf 111914）：100 费 10/10 的中立传说随从。卡表文本「每当一张牌被抽到，使用或摧毁时，本牌的法力值消耗便减少
    /// （1）点。战吼：消灭所有其他随从。」
    /// 规则出处（Hearthstone Wiki 的 The Ceaseless Expanse 页，2026-12-13 下载原页读过）：卡面「Costs (1) less for each time a card was
    /// drawn, played, or destroyed. Battlecry: Destroy all other minions.」；补丁 35.0.0.237510（2026-03-10）「Now costs 100 (Down from
    /// 125).」，补丁 32.0.0.217964（2025-03-18）攻击和生命 15 → 10；官方论坛搜过，这张卡没有员工帖。
    /// 页面备注「This card is also discounted by cards that are destroyed from the deck, such as through Altar of Fire, not just cards
    /// destroyed on the battlefield.」
    /// 全标签 COST=100 ATK=10 HEALTH=10，带战吼标签（218=1）。
    /// 计数在 Actions/GameCountersRules（抽到、打出、被消灭各记在玩家身上，不靠 History）。卡面没有写「你的」，页面也没有写只算一方，
    /// 这里两边的都算（读法，追踪表第 9 节）。费用走引擎的动态费用光环（AdaptiveCostEffect，血肉巨人的同一个写法），在手里时现算。
    /// 战吼「消灭所有其他随从」是消灭，不是移出对局：走引擎的 DestroyTask（除了来源之外的所有随从），经过死亡结算，亡语照常。
    /// </summary>
    internal static class TheCeaselessExpanse
    {
        [LeagueCard("GDB_142", 111914, Version = "351cda6664ac")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                Aura = new AdaptiveCostEffect(Discount),
                PowerTask = new DestroyTask(EntityType.ALLMINIONS_NOSOURCE)
            };
        }

        // 到现在为止，两边一共抽到、打出、消灭了多少张牌。
        private static int Discount(IPlayable playable)
        {
            var game = playable.Game;
            return GameCountersRules.Both(game, GameCountersRules.Drawn) + GameCountersRules.Both(game, GameCountersRules.Played)
                + GameCountersRules.Both(game, GameCountersRules.Destroyed);
        }
    }
}
