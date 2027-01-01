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
using System.Linq;
using System.Collections.Generic;
using System.Xml.Linq;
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
	public partial class TrollCardsGen
	{
		private static void Define_TRL_246(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - WARLOCK
			// [TRL_246] Void Contract - COST:8
			// - Set: troll, Rarity: epic
			// --------------------------------------------------------
			// Text: Destroy half of each player's deck.
			// --------------------------------------------------------
			cards.Add("TRL_246", new CardDef(new Power
			{
				PowerTask = new CustomTask((g, c, s, t, stack) =>
				{
					DeckZone deck = c.DeckZone;
					SetasideZone setaside = c.SetasideZone;
					for (int i = (int)Math.Ceiling(deck.Count / 2.0) - 1; i >= 0; i--)
						setaside.Add(deck.Remove(i));

					deck = c.Opponent.DeckZone;
					setaside = c.Opponent.SetasideZone;
					for (int i = (int)Math.Ceiling(deck.Count / 2.0) - 1; i >= 0; i--)
						setaside.Add(deck.Remove(i));
				})
			}));
		}
	}
}
