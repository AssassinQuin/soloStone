using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Zones;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;
// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets.Standard
{
	public partial class UldumCardsGen
	{
		private static void Define_ULD_715t(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- WEAPON - ROGUE
			// [ULD_715t] Plagued Knife (*) - COST:1 [ATK:2/HP:0]
			// - Set: uldum,
			// --------------------------------------------------------
			// Text: <b>Poisonous</b>
			// --------------------------------------------------------
			// GameTag:
			// - DURABILITY = 2
			// - POISONOUS = 1
			// --------------------------------------------------------
			cards.Add("ULD_715t", new CardDef(new Power
			{
				// TODO [ULD_715t] Plagued Knife && Test: Plagued Knife_ULD_715t
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
