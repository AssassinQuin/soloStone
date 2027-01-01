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
		private static void Define_AT_072(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - WARRIOR
			// [AT_072] Varian Wrynn - COST:10 [ATK:7/HP:7]
			// - Set: tgt, Rarity: legendary
			// --------------------------------------------------------
			// Text: <b>Battlecry:</b> Draw 3 cards.
			//       Put any minions you drew directly into the battlefield.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("AT_072", new CardDef(new Power
			{
				// A selected minion goes straight to the battlefield without draw triggers while there is room.
				// The usual draw path handles other cards, a full board, and fatigue.
				PowerTask = new FuncNumberTask(p =>
				{
					var c = p.Controller;
					for (int i = 0; i < 3; i++)
					{
						if (p.Game.State == SabberStoneCore.Enums.State.COMPLETE) break;
						var deck = c.DeckZone;
						var selected = deck.IsEmpty ? null : deck[deck.NextDrawIndex()];
						if (selected is Minion minion && !c.BoardZone.IsFull)
						{
							deck.Remove(minion);
							SabberStoneCore.Actions.Generic.SummonBlock(p.Game, minion, -1, p);
						}
						else
							SabberStoneCore.Actions.Generic.Draw(c, selected);
					}
					return 0;
				})
			}));
		}
	}
}
