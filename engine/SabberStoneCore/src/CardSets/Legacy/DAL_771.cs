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
		private static void Define_DAL_771(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DAL_771] Soldier of Fortune - COST:4 [ATK:5/HP:6]
			// - Race: elemental, Set: dalaran, Rarity: common
			// --------------------------------------------------------
			// Text: Whenever this minion attacks, give your opponent a Coin.
			// --------------------------------------------------------
			cards.Add("DAL_771", new CardDef(new Power
			{
				Trigger = TriggerBuilder.Type(TriggerType.ATTACK)
					.SetTask(new AddCardTo("GAME_005", EntityType.OP_HAND, 2))
					.SetSource(TriggerSource.SELF)
			}));
		}
	}
}
