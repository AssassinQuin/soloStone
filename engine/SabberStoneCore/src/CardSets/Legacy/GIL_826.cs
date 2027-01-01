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

#if NOSPAN
using SabberStoneCore.Model.Zones;
#else
using System;
#endif
using System.Collections.Generic;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;



// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets
{
	public partial class HofCardsGen
	{
		private static void Define_GIL_826(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [GIL_826] Baku the Mooneater - COST:9 [ATK:7/HP:8]
			// - Race: beast, Set: gilneas, Rarity: legendary
			// --------------------------------------------------------
			// Text: [x]<b>Start of Game:</b>
			//       If your deck has only odd-
			//       Cost cards, upgrade
			//       your Hero Power.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - COLLECTIONMANAGER_FILTER_MANA_ODD = 1
			// - START_OF_GAME = 1
			// --------------------------------------------------------
			cards.Add("GIL_826", new CardDef(new Power
			{
				Trigger = new Trigger(TriggerType.GAME_START)
				{
					TriggerActivation = TriggerActivation.DECK,
					Condition = SelfCondition.HasNoEvenCostInDeck,
					SingleTask = SpecificTask.JusticarTrueheart,
					RemoveAfterTriggered = true
				}
			}));
		}
	}
}
