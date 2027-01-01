#region copyright
// SabberStone, Hearthstone Simulator in C# .NET Core
// Copyright (C) 2017-2019 SabberStone Team, darkfriend77 & rnilva
//
// SabberStone is free software: you can redistribute it and/or modify
// it under the terms of the GNU Affero General Public License as
// published by the Free Software Foundation, either version 3 of the
// License.
// SabberStone is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU Affero General Public License for more details.
#endregion
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;

// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets
{
	public static partial class IcecrownCardsGen
	{
		private static void Define_ICC_841(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - WARLOCK
			// [ICC_841] Blood-Queen Lana'thel - COST:5 [ATK:1/HP:6]
			// - Set: icecrown, Rarity: legendary
			// --------------------------------------------------------
			// Text: [x]<b>Lifesteal</b>
			//       Has +1 Attack for each
			//       card you've discarded
			//       this game.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - LIFESTEAL = 1
			// --------------------------------------------------------
			cards.Add("ICC_841", new CardDef(new Power
			{
				// TODO [ICC_841] Blood-Queen Lana'thel && Test: Blood-Queen Lana'thel_ICC_841
				InfoCardId = "ICC_841e",
				//PowerTask = ComplexTask.Create(
				//	new IncludeTask(EntityType.SOURCE),
				//	new FuncNumberTask(p => p.Controller.DiscardedEntities.Count),
				//	new AddEnchantmentTask("ICC_841e", EntityType.SOURCE, true))
				Aura = new AdaptiveEffect(GameTag.ATK, EffectOperator.ADD, p => p.Controller.NumDiscardedThisGame)
			}));
		}
	}
}
