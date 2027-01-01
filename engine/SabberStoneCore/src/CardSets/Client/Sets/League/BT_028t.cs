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

        // 索拉瑞安 Prime（BT_028t，dbf 56718）：7 费 7/7 传说。「Spell Damage +1 Battlecry: Cast 5 random Mage spells
        // (targets enemies if possible).」法强 +1 按引擎的写法（SPELLPOWER 的 Enchant）；五张随机法师法术走引擎的
        // CastRandomSpellTask（目标选择它自己处理）。
        [LeagueCard("BT_028t", 56718, Version = "3a3ba77cd3f4")]
        internal static void ConfigureSolarianPrime(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Enchant = new Enchant(new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 1)),
                PowerTask = new CustomTask((game, controller, source, target, stack) => {
                    for (int i = 0; i < 5; i++)
                        new CastRandomSpellTask(spell => CardClassRules.IsAllowedInDeck(spell, CardClass.MAGE))
                            .Process(game, controller, source, null, stack);
                })
            };
        }
    }
}
