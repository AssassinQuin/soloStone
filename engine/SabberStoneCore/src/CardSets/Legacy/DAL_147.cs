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
		private static void Define_DAL_147(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - PALADIN
			// [DAL_147] Dragon Speaker - COST:5 [ATK:3/HP:5]
			// - Set: dalaran, Rarity: epic
			// --------------------------------------------------------
			// Text: <b>Battlecry:</b> Give all Dragons in your hand +3/+3.
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("DAL_147", new CardDef(new Power
			{
				PowerTask = ComplexTask.Create(
					new IncludeTask(EntityType.HAND),
					new FilterStackTask(SelfCondition.IsRace(Race.DRAGON)),
					new AddEnchantmentTask("DAL_147e", EntityType.STACK))
			}));
		}
	}
}
