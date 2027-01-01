using System;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;
// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets.Standard
{
	public partial class DalaranCardsGen
	{
		private static void Define_DAL_726(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- MINION - SHAMAN
			// [DAL_726] Scargil - COST:4 [ATK:4/HP:4]
			// - Race: murloc, Set: dalaran, Rarity: legendary
			// --------------------------------------------------------
			// Text: Your Murlocs cost (1).
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - AURA = 1
			// --------------------------------------------------------
			cards.Add("DAL_726", new CardDef(new Power
			{
				Aura = new Aura(AuraType.HAND, "DAL_726e")
				{
					Condition = SelfCondition.IsRace(Race.MURLOC)
				}
			}));
		}
	}
}
