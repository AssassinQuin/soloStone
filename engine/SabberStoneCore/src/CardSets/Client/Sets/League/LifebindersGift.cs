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
    /// 引擎的约定是 &lt;ID&gt;a、&lt;ID&gt;b，卡表里没有，所以这张牌在自己的 Configure 里声明实际的选项牌。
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

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 96146c8df2b3）。
        [LeagueCard("TTN_955", 100093, Version = "96146c8df2b3")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 抉择牌自己没有效果，效果在两个选项牌上；选项牌照卡面的顺序声明。
            card.Power = new Power();
            card.ChooseOneOptions = new[] { "TTN_955A", "TTN_955B" };
        }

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

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 2a77d28f3f92）。
        [LeagueCard("TTN_955B", 100095, Version = "2a77d28f3f92")]
        internal static void ConfigureGrowth(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new IncludeTask(EntityType.HAND),
                    new FilterStackTask(SelfCondition.IsSpell),
                    new AddEnchantmentTask("TTN_955Be", EntityType.STACK))
            };
        }

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 b58a6ce608b1）。
        [LeagueCard("TTN_955Be", 101995, Version = "b58a6ce608b1")]
        internal static void ConfigureGrowthEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(1)) };
        }
    }
}
