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
		private static void Define_DAL_582t(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - NEUTRAL
			// [DAL_582t] Felhound Portal (*) - COST:2
			// - Set: dalaran,
			// --------------------------------------------------------
			// Text: <b>Casts When Drawn</b>
			//       Summon a 2/2 Felhound with <b>Rush</b>.
			// --------------------------------------------------------
			// GameTag:
			// - TOPDECK = 1
			// --------------------------------------------------------
			// RefTag:
			// - RUSH = 1
			// - CASTSWHENDRAWN = 1
			// --------------------------------------------------------
			var felhoundPortal = ComplexTask.Create(
				new ConditionTask(EntityType.SOURCE, SelfCondition.IsNotBoardFull),
				new FlagTask(true, new SummonTask("DAL_582t2")),
				new DrawTask());
			cards.Add("DAL_582t", new CardDef(new Power
			{
				PowerTask = felhoundPortal,
				TopdeckTask = felhoundPortal
			}));
		}
	}
}
