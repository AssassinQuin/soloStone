using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 鲜活孢子（BT_101）：「使你的所有随从获得『亡语：再次召唤本随从。』」
    /// 给场面上的每个随从挂 Glowcapped 附魔（BT_101e，衍生附魔卡牌）：附魔把宿主的
    /// DEATHRATTLE 标签置 1 并带一个亡语任务——宿主死时照它的当前攻血（伤害不算）召唤一只
    /// 新的（照 BE 套 NzothDreamsEnd 的「附魔授予亡语」写法；引擎的授与亡语按宿主自己的块结算）。
    /// </summary>
    internal static class VividSpores
    {
        internal const int DbfId = 56412;
        internal const int EnchantDbfId = 57684;   // BT_101e「Glowcapped」
        internal const string EnchantId = "BT_101e";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 3380c794f358）。
        [LeagueCard("BT_101", 56412, Version = "3380c794f358")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new AddEnchantmentTask(EnchantId, EntityType.MINIONS) };
        }
    }

    /// <summary>
    /// Glowcapped（BT_101e）：授予「亡语：再次召唤本随从」的附魔。
    /// </summary>
    internal static class Glowcapped
    {
        internal const int DbfId = 57684;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 5196a0fae41e）。
        [LeagueCard("BT_101e", 57684, Version = "5196a0fae41e")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Enchant = new Enchant(GameTag.DEATHRATTLE, EffectOperator.SET, 1),
                DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    // 引擎的授与亡语按宿主自己的块结算（附魔在 target、宿主在 source），两个方向都认一下。
                    var enchantment = s as Model.Entities.Enchantment ?? t as Model.Entities.Enchantment;
                    var host = (enchantment?.Target ?? s) as Minion;
                    if (host == null || host.Controller.BoardZone.IsFull) return;
                    var copy = Entity.FromCard(host.Controller, host.Card);
                    new Enchant(Effects.SetAttack(host[GameTag.ATK]), Effects.SetMaxHealth(host[GameTag.HEALTH]))
                        .ActivateTo(copy);
                    Generic.SummonBlock(g, (Minion)copy, -1, host);
                })
            };
        }
    }
}
