// 缚链者拉兹（CFM_020）在战吼结算时检查当前牌库。拉兹强化挂在玩家身上，技能更换后仍生效。
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class RazaTheChained
    {
        private const string Discount = "CFM_020e";

        [LeagueCard("CFM_020", 40323, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                InfoCardId = Discount,
                PowerTask = ComplexTask.Create(
                    new ConditionTask(EntityType.SOURCE, SelfCondition.IsNoDupeInDeck),
                    new FlagTask(true, new AddEnchantmentTask(Discount, EntityType.CONTROLLER)))
            };
        }

        [LeagueCard("CFM_020e", 40762, UsesLegacy = true)]
        internal static void ConfigureDiscount(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Aura = new Aura(AuraType.HEROPOWER, Effects.SetCost(0)) };
        }
    }
}
