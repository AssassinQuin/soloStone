using SabberStoneCore.Enchants;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 湍流旋涡（TSC_209）：「消灭所有随从及其所有的复制（无论它们在哪）。」
    /// 先把两边的场上随从（引擎的 Interactable）标死，走完整的死亡处理（亡语照发）；
    /// 再把两边手牌和牌库里、同卡牌身份（Card.Identity，重印也算同一张）的原实体销毁掉。
    /// 场外销毁用引擎的销毁块（Generic.DestroyCardBlock，「被销毁」的效果当场结算），
    /// 和液压压裂在真实对局里核实过的销毁语义一致。
    /// 复制的名单按施放那一瞬间的场上随从定，之后亡语新召唤的随从不再追杀。
    /// </summary>
    internal static class Whirlpool
    {
        internal const int DbfId = 72481;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 33e64123d662）。
        [LeagueCard("TSC_209", 72481, Version = "33e64123d662")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                var minions = g.Player1.BoardZone.Interactable.Concat(g.Player2.BoardZone.Interactable).ToArray();
                var identities = minions.Select(m => m.Card.Identity).ToHashSet();
                foreach (var minion in minions)
                    minion.ToBeDestroyed = true;
                g.DeathProcessingAndAuraUpdate();
                foreach (var owner in new[] { g.Player1, g.Player2 })
                    foreach (var playable in owner.HandZone.Concat(owner.DeckZone).ToArray())
                        if (identities.Contains(playable.Card.Identity))
                            Generic.DestroyCardBlock(owner, playable);
            }) };
        }
    }
}
