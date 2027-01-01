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
using System.Linq;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.src.Loader;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets
{
	public partial class TgtCardsGen
	{
		private static void Define_AT_078(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - PALADIN
			// [AT_078] Enter the Coliseum - COST:6
			// - Set: tgt, Rarity: epic
			// --------------------------------------------------------
			// Text: Destroy all minions except each player's highest Attack minion.
			// --------------------------------------------------------
			cards.Add("AT_078", new CardDef(new Power
			{
				// 37.0: each player keeps one minion with the highest Attack; a tie is broken at random, a lone minion is kept.
				PowerTask = new FuncNumberTask(p =>
				{
					var boards = new[] { p.Controller.BoardZone.Interactable, p.Controller.Opponent.BoardZone.Interactable };
					if (p.Game.History) p.Game.PowerHistory.TargetRange(boards.SelectMany(board => board.Select(m => m.Id)));
					foreach (var minions in boards)
					{
						if (minions.Length == 0) continue;
						int max = int.MinValue;
						var top = new List<Minion>();
						foreach (var minion in minions)
						{
							int atk = minion.AttackDamage;
							if (atk > max) { max = atk; top.Clear(); }
							if (atk == max) top.Add(minion);
						}
						var keep = top[0];
						if (top.Count > 1)
						{
							keep = top[p.Game.Random.Next(top.Count)];
							p.Game.OnRandomHappened(true);
						}
						foreach (var minion in minions)
							if (minion != keep)
							{
								Actions.DeathContextRules.RecordDestroy(minion, p);
								minion.Destroy();
							}
					}
					return 0;
				})
			}));
		}
	}
}
