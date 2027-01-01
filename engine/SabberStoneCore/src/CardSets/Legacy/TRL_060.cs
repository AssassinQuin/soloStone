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
		private static void Define_TRL_060(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- MINION - SHAMAN
			// [TRL_060] Spirit of the Frog - COST:3 [ATK:0/HP:3]
			// - Set: troll, Rarity: rare
			// --------------------------------------------------------
			// Text: [x]<b>Stealth</b> for 1 turn.
			//       Whenever you cast a spell,
			//       draw a spell from your deck
			//       that costs (1) more.
			// --------------------------------------------------------
			// GameTag:
			// - STEALTH = 1
			// --------------------------------------------------------
			cards.Add("TRL_060", new CardDef(new Power
			{
				Trigger = TriggerLibrary.SpiritTrigger(TriggerBuilder.Type(TriggerType.CAST_SPELL)
					.SetTask(new CustomTask((g, c, s, t, stack) =>
					{
						int cost = t[GameTag.TAG_LAST_KNOWN_COST_IN_HAND] + 1;
						ReadOnlySpan<IPlayable> deck = c.DeckZone.GetSpan();
						List<int> indices = new List<int>();
						for (int i = 0; i < deck.Length; i++)
							if (deck[i].Card.Type == CardType.SPELL && deck[i].Cost == cost)
								indices.Add(i);
						if (indices.Count == 0) return;
						if (indices.Count == 1)
						{
							Generic.Draw(c, deck[indices[0]]);
							return;
						}

						g.OnRandomHappened(true);
						Generic.Draw(c, deck[indices.Choose(g.Random)]);
					}))
					.SetSource(TriggerSource.FRIENDLY)
					.GetTrigger())
			}));
		}
	}
}
