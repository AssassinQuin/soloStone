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
		private static void Define_DAL_009(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- SPELL - SHAMAN
			// [DAL_009] Hagatha's Scheme - COST:5
			// - Set: dalaran, Rarity: rare
			// --------------------------------------------------------
			// Text: Deal $@ damage
			//       to all minions.
			//       <i>(Upgrades each turn!)</i> @spelldmg
			// --------------------------------------------------------
			// GameTag:
			// - TAG_SCRIPT_DATA_NUM_1 = 1
			// --------------------------------------------------------
			cards.Add("DAL_009", new CardDef(new Power
			{
				PowerTask = ComplexTask.Scheme(new DamageNumberTask(EntityType.ALLMINIONS)),
				Trigger = TriggerLibrary.UpgradeEachTurn
			}));
		}
	}
}
