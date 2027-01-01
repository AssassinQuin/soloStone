using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class HornOfFeasting
    {
        [LeagueCard("DINO_136", DbfId, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g,c,s,t,stack) => {
                bool outcast = OutcastRules.PlayedFromEdge((IPlayable)s);
                var ctx = new EffectContext(g,c.Id,s.Id);
                for (int i=0; i<3; i++) {
                    int summoned = ctx.Summon("DINO_136t");
                    if (summoned != 0 && outcast) Generic.AddEnchantmentBlock(g,Cards.FromId("DINO_136e"),(IPlayable)s,g.IdEntityDic[summoned]);
                    g.DeathProcessingAndAuraUpdate();
                }
            }) };
        }
    }
}
