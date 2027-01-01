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
	public partial class BoomsdayCardsGen
	{
		private static void Define_BOT_573(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [BOT_573] Subject 9 - COST:5 [ATK:4/HP:4]
			// - Race: beast, Set: boomsday, Rarity: legendary
			// --------------------------------------------------------
			// Text: <b>Battlecry:</b> Draw 5 different <b>Secrets</b> from your deck.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - BATTLECRY = 1
			// --------------------------------------------------------
			// RefTag:
			// - SECRET = 1
			// --------------------------------------------------------
			cards.Add("BOT_573", new CardDef(new Power
			{
				PowerTask = new FuncNumberTask(source =>
				{
					Dictionary<int, Spell> secrets = new Dictionary<int, Spell>();
					ReadOnlySpan<IPlayable> deck = source.Controller.DeckZone.GetSpan();
					for (int i = 0; i < deck.Length; i++)
						if (deck[i] is Spell s && s.IsSecret && !secrets.ContainsKey(s.Card.Identity)) // one per card, a reprint is the same card (#225)
							secrets.Add(s.Card.Identity, s);
					foreach (KeyValuePair<int, Spell> item in secrets)
						Generic.DrawBlock.Invoke(source.Controller, item.Value);
					return 0;
				})
			}));
		}
	}
}
