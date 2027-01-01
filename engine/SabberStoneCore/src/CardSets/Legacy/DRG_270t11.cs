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
	public partial class DragonsCardsGen
	{
		private static void Define_DRG_270t11(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------- SPELL - MAGE
			// [DRG_270t11] Malygos's Missiles (*) - COST:1
			// - Set: dragons,
			// --------------------------------------------------------
			// Text: Deal $6 damage randomly split among all enemies. @spelldmg
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - ImmuneToSpellpower = 1
			// --------------------------------------------------------
			cards.Add("DRG_270t11", new CardDef(new Power
			{
				// TODO [DRG_270t11] Malygos's Missiles && Test: Malygos's Missiles_DRG_270t11
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
