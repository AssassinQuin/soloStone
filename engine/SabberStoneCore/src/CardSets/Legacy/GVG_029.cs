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
using SabberStoneCore.Actions;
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
	public partial class GvgCardsGen
	{
		private static void Define_GVG_029(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- SPELL - SHAMAN
			// [GVG_029] Ancestor's Call - COST:4
			// - Set: gvg, Rarity: epic
			// --------------------------------------------------------
			// Text: Put a random minion from each player's hand into the battlefield.
			// --------------------------------------------------------
			cards.Add("GVG_029", new CardDef(new Power
			{
				// Each hand is handled on its own: an empty hand or a full board on one side never cancels the other side.
				PowerTask = new CustomTask((g, c, s, t, stack) =>
				{
					foreach (var owner in new[] { c, c.Opponent })
					{
						if (owner.BoardZone.IsFull) continue;
						var minions = owner.HandZone.GetAll(card => card.Card.Type == CardType.MINION);
						if (minions.Length == 0) continue;
						var pick = minions[g.Random.Next(minions.Length)];
						g.OnRandomHappened(true);
						owner.HandZone.Remove(pick);
						Generic.SummonBlock(g, (Minion)pick, -1, s);
					}
				})
			}));
		}
	}
}
