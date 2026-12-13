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
    /// <summary>
    /// 生命缚誓者的礼物（TTN_955）：「抉择：随机获取2张自然法术牌；或者使你手牌中法术牌的法力值消耗减少（1）点。」
    /// 抉择的两个选项是衍生法术 TTN_955A（自然法术）和 TTN_955B（减费），编号是卡表里的（大写 A、B）；
    /// 引擎的约定是 &lt;ID&gt;a、&lt;ID&gt;b，卡表里没有，所以在 Loader/ChooseOneOptions.Resolve 里为这张卡登记了实际的选项牌。
    /// 「随机获取自然法术」从对局的随机池里抽（OfflinePoolDeclarations.NatureSpell：任意职业的自然法术），
    /// 池按 OfflinePool 特性为这张选项牌登记；联赛对局里这个池是整个狂野池里有行为的可收集自然法术。
    /// 减费用衍生附魔 TTN_955Be，只落在手牌里的法术牌上。
    /// </summary>
    internal static class LifebindersGift
    {
        internal const int DbfId = 100093;
        internal const int BloomDbfId = 100094;
        internal const int GrowthDbfId = 100095;
        internal const int GrowthEnchantDbfId = 101995;

        // 这张选项牌用到的随机池：自然法术，任意职业的都行。EffectContext.PickRandomCard 要求配方、筛选模板和费用绑定都有登记。
        // 打出抉择牌时引擎交给选项牌效果的来源是母牌生命缚誓者的礼物（TTN_955），所以取池时按选项牌自己的编号认这张登记。
        [OfflinePool("TTN_955A", BloomDbfId)]
        internal static PoolRequirement[] BloomPool() =>
            new[] { new PoolRequirement("nature-spell", OfflinePoolDeclarations.NatureSpell(), new[] { "DRUID" }) };

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            // 抉择牌自己没有效果，效果在两个选项牌上。
            card.Power = new Power();
        }

        internal static void ConfigureBloom(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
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

        internal static void ConfigureGrowth(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new IncludeTask(EntityType.HAND),
                    new FilterStackTask(SelfCondition.IsSpell),
                    new AddEnchantmentTask("TTN_955Be", EntityType.STACK))
            };
        }

        internal static void ConfigureGrowthEnchant(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(1)) };
        }
    }
}
