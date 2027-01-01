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

namespace SabberStoneCore.CardSets
{
	public static partial class LootapaloozaCardsGen
	{
		private static void Define_LOOT_522(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- SPELL - HUNTER
			// [LOOT_522] Crushing Walls - COST:7
			// - Set: lootapalooza, Rarity: epic
			// --------------------------------------------------------
			// Text: Destroy your opponent's left and right-most minions.
			// --------------------------------------------------------
			cards.Add("LOOT_522", new CardDef(new Power
			{
				PowerTask = ComplexTask.Create(
					new IncludeTask(EntityType.SOURCE),
					new FuncPlayablesTask(p =>
					{
						// untouchable-ok: Physical edges control selection; the selected slots are checked below.
						BoardZone board = p[0].Controller.Opponent.BoardZone;
						if (board.HasLocations)
						{
							// UNPINNED: locations at physical edges do not expose a minion behind them.
							var edges = new List<IPlayable>(2);
							var left = board.GetSlot(0) as Minion;
							var right = board.GetSlot(board.SlotCount - 1) as Minion;
							if (left != null && !left.Untouchable) edges.Add(left);
							if (right != null && right != left && !right.Untouchable) edges.Add(right);
							return edges;
						}
						if (board.Count == 0)
							return new List<IPlayable>(0);
						if (board.Count < 3)
							return board.GetAll().Cast<IPlayable>().ToList();

						var list = new List<IPlayable>(2);
						if (!board[0].Untouchable)
							list.Add(board[0]);
						if (!board[board.Count - 1].Untouchable)
							list.Add(board[board.Count - 1]);

						return list;
					}),
					new DestroyTask(EntityType.STACK))
			}));
		}
	}
}
