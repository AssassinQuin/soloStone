using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class Glowcapped
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 5196a0fae41e）。
        [LeagueCard("BT_101e", 57684, Version = "6fae77d7da03")]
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
