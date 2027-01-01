using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class UndercoverCultist
    {
        [LeagueCard("TLC_101", DbfId, StandardModule = true, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Aura = new Aura(AuraType.SELF, "TLC_101e") {
                Condition = SelfCondition.IsDamaged, Restless = true
            } };
        }
    }
}

namespace SabberStoneCore.CardSets.Standard
{
	using System.Collections.Generic;
	using SabberStoneCore.Auras;
	using SabberStoneCore.Conditions;
	using SabberStoneCore.Enchants;
	using SabberStoneCore.Enums;
	using SabberStoneCore.Model;
	using SabberStoneCore.src.Loader;
	using SabberStoneCore.Tasks;
	using SabberStoneCore.Tasks.SimpleTasks;

	public static partial class StandardProofCardsGen
	{
		private static void Define_TLC_101(Dictionary<string, CardDef> cards)
		{
			cards.Add("TLC_101", new CardDef(new Power
			{
				Aura = new EnrageEffect(AuraType.SELF, "TLC_101e")
			}));
		}
	}
}
