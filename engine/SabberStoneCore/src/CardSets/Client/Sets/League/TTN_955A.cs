using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class LifebindersGift
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 d74ef1db5865）。
        [LeagueCard("TTN_955A", 100094, Version = "d74ef1db5865")]
        internal static void ConfigureBloom(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = new CustomTask((g, c, s, t, k) => {
                    var context = new EffectContext(g, c.Id, s.Id, t?.Id, k);
                    for (int i = 0; i < 2; i++)
                    {
                        Card spell = context.PickRandomCard(OfflinePoolDeclarations.NatureSpell(), recipeDbfId: BloomDbfId);
                        // 池里一张都没有就不添加。
                        if (spell == null) break;
                        Generic.AddHandPhase(c, Entity.FromCard(c, spell, new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id }));
                    }
                })
            };
        }
    }
}
