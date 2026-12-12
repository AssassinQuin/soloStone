using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enchants;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 清理污染（YOG_502，dbf 100875）：4 费战士法术。「造成等同于你的护甲值的伤害，由所有随从分摊。熔锻：先获得3点护甲值。」
    /// 熔锻是手牌动作（Actions/HandActionRules，通用手牌动作 HAND_ACTION）：在手里花 2 费把这张牌换成熔锻版 YOG_502t，位置不变。
    /// 伤害是结算时护甲值那么多，每个随从各受这么多（法术伤害照算）；没有护甲就什么都不发生。
    /// </summary>
    internal static class Sanitize
    {
        private static ISimpleTask ArmorDamage(bool gainFirst) => new CustomTask((g, c, s, t, k) => {
            if (gainFirst) new ArmorTask(3).Process(g, c, s, null, k);
            if (c.Hero.Armor > 0)
                new EffectContext(g, c.Id, s.Id, null, k).DamageBatch(
                    c.BoardZone.Concat(c.Opponent.BoardZone).Select(m => m.Id), c.Hero.Armor, true);
        });

        [LeagueCard("YOG_502", 100875, Version = "777e86d4f978")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.ForgeTarget = "YOG_502t";
            card.Power = new Power { PowerTask = ArmorDamage(false) };
        }

        // 熔锻后的清理污染（YOG_502t）：先获得 3 点护甲值，再照护甲值伤害。
        [LeagueCard("YOG_502t", 100876, Version = "eb4837c0d848")]
        internal static void ConfigureForged(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = ArmorDamage(true) };
        }
    }
}
