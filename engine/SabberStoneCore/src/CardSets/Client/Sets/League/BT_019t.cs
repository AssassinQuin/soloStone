// 铁锈特使拉斯维克斯的亡语和九种终极传说随从的效果。
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class EnvoyRustwix
    {

        [LeagueCard("BT_019t", 57478, Version = "ccbea0976a3e")]
        internal static void ConfigureMurgurglePrime(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = new CustomTask((game, controller, source, target, stack) => {
                    var context = new EffectContext(game, controller.Id, source.Id, target?.Id, stack);
                    for (int i = 0; i < 4; i++)
                    {
                        if (controller.BoardZone.IsFull) return;
                        Card pick = context.PickRandomCard(
                            OfflinePoolFilter.Random(type: CardType.MINION, race: Race.MURLOC), recipeDbfId: 57478);
                        if (pick == null) continue;
                        context.Summon(pick.Id);
                        ((Minion)controller.BoardZone[^1])[GameTag.DIVINE_SHIELD] = 1;
                    }
                })
            };
        }
    }
}
