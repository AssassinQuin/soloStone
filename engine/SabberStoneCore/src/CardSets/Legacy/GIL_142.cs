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

using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;

// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets.Standard
{
	public partial class GilneasCardsGen
	{
		private static void Define_GIL_142(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- MINION - PRIEST
			// [GIL_142] Chameleos - COST:1 [ATK:1/HP:1]
			// - Race: beast, Set: gilneas, Rarity: legendary
			// --------------------------------------------------------
			// Text: Each turn this is in your hand, transform it into a card your opponent is holding.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// --------------------------------------------------------
			cards.Add("GIL_142", new CardDef(new Power
			{
				Trigger = new Trigger(TriggerType.TURN_START)
				{
					TriggerActivation = TriggerActivation.HAND,
					SingleTask = new CustomTask((g, c, s, t, stack) =>
					{
						if (s.Zone?.Type != Zone.HAND)
							return;

						Card pick = c.Opponent.HandZone.Random?.Card;
						if (pick == null) return;
						IPlayable result = Generic.ChangeEntityBlock.Invoke(c, (IPlayable)s, pick, true);
						Generic.AddEnchantmentBlock(g, Cards.FromId("GIL_142e"), (IPlayable)s, result, 0, 0, 0);
						return;
					}),
					FastExecution = true
				}
			}));
		}
	}
}
