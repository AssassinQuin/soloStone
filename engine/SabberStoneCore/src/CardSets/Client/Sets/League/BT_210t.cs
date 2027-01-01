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

        // 西索 Prime（BT_210t，dbf 57631）：8 费 4/4 传说。「Rush Battlecry: Summon 3 copies of this minion.」
        // 突袭在定义里；战吼召唤三个本体（新实体、基础数值），场满就停（放得下几个放几个）。
        [LeagueCard("BT_210t", 57631, Version = "6cd35271b5e3")]
        internal static void ConfigureZixorPrime(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = new CustomTask((game, controller, source, target, stack) => {
                    for (int i = 0; i < 3; i++)
                    {
                        if (controller.BoardZone.IsFull) return;
                        var copy = (Minion)Entity.FromCard(controller, card,
                            new EntityData { { GameTag.DISPLAYED_CREATOR, source.Id } });
                        Generic.SummonBlock(game, copy, -1, source);
                    }
                })
            };
        }
    }
}
