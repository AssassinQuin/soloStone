using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class CorsairCache
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 572a4deb8e40）。
        [LeagueCard("BT_124", 56512, Version = "572a4deb8e40")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
                var drawn = ctx.DrawWhere(p => p.Card.Type == CardType.WEAPON);
                if (drawn != null)
                    Generic.AddEnchantmentBlock(g, Cards.FromId(EnchantId), (IPlayable)s, drawn);
            }) };
        }
    }
}
