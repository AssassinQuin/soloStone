using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class UndercoverCultist
    {

        [LeagueCard("TLC_101e", 119782, StandardModule = true, UsesLegacy = true)]
        internal static void ConfigureEnrage(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(3)) };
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
		private static void Define_TLC_101e(Dictionary<string, CardDef> cards)
		{
			cards.Add("TLC_101e", new CardDef(new Power
			{
				Enchant = global::SabberStoneCore.Enchants.Enchants.GetAutoEnchantFromText("TLC_101e")
			}));
		}
	}
}
