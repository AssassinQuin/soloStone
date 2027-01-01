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

        // 瓦什奇 Prime（BT_109t，dbf 56626）：7 费 5/4 传说。「Spell Damage +1 Battlecry: Draw 3 spells. Reduce their Cost by (3).」
        // 抽三张法术（DrawWhere），抽到的每张永久减 3 费（CostRules.AddModifier，公诉人法槌同一条路）。
        [LeagueCard("BT_109t", 56626, Version = "0b39b1e30227")]
        internal static void ConfigureVashjPrime(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Enchant = new Enchant(new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 1)),
                PowerTask = new CustomTask((game, controller, source, target, stack) => {
                    var context = new EffectContext(game, controller.Id, source.Id, target?.Id, stack);
                    for (int i = 0; i < 3; i++)
                    {
                        IPlayable drawn = context.DrawWhere(p => p.Card.Type == CardType.SPELL);
                        if (drawn is Playable playable)
                            CostRules.AddModifier(playable, EffectOperator.SUB, 3);
                    }
                })
            };
        }
    }
}
