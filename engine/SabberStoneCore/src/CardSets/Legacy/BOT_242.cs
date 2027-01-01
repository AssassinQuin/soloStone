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
		private static void Define_BOT_242(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ SPELL - ROGUE
			// [BOT_242] Myra's Unstable Element - COST:5
			// - Fac: neutral, Set: boomsday, Rarity: legendary
			// --------------------------------------------------------
			// Text: Draw the rest of
			//       your deck.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// --------------------------------------------------------
			cards.Add("BOT_242", new CardDef(new Power
			{
				// TODO Test: Myra's Unstable Element_BOT_242
				//PowerTask = new FuncNumberTask(p =>
				//{
				//	Controller c = p.Controller;
				//	while (!c.DeckZone.IsEmpty)
				//		Generic.Draw(c);
				//	return 0;
				//})
				PowerTask = new CustomTask((g, c, s, t, stack) =>
				{
					int count = c.HandZone.FreeSpace;
					for (int i = 0; i < count; i++)
						Generic.Draw(c);
					for (int i = c.DeckZone.Count - 1; i >= 0; i--)
						c.SetasideZone.Add(c.DeckZone.Remove(i));
				})
			}));
		}
	}
}
