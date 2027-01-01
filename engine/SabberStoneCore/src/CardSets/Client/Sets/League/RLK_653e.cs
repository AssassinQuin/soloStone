using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class InfectiousGhoul
    {

        // 感染（RLK_653e，dbf 86167）：「Deathrattle: Summon an Infectious Ghoul.」附魔的亡语：宿主死时召唤一个本体复制。
        [LeagueCard("RLK_653e", 86167, Version = "38e9b239d639")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                DeathrattleTask = new CustomTask((game, controller, source, target, stack) => {
                    if (controller.BoardZone.IsFull) return;
                    int position = EffectContext.DeathrattlePosition(controller, target);
                    Generic.SummonBlock(game, (Minion)Entity.FromCard(controller, Cards.FromId("RLK_653"),
                        new EntityData { { GameTag.DISPLAYED_CREATOR, source.Id } }), position, target);
                })
            };
        }
    }
}
