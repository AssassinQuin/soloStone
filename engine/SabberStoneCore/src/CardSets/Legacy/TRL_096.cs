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
		private static void Define_TRL_096(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [TRL_096] Griftah - COST:4 [ATK:4/HP:5]
			// - Set: troll, Rarity: legendary
			// --------------------------------------------------------
			// Text: [x]<b>Battlecry:</b> <b>Discover</b> two
			//       cards. Give one to your
			//       opponent at random.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - BATTLECRY = 1
			// --------------------------------------------------------
			// RefTag:
			// - DISCOVER = 1
			// --------------------------------------------------------
			cards.Add("TRL_096", new CardDef(new Power
			{
				PowerTask = new DiscoverTask(choiceAction: ChoiceAction.STACK,
					afterDiscoverTask: new CustomTask((g, c, s, t, stack) =>
					{
						for (int i = stack.Playables.Count - 1; i >= 0; i--)
						{
							IPlayable p = stack.Playables[i];
							c.SetasideZone.Remove(p);
						}

						g.OnRandomHappened(true);
						int pick = g.Random.Next(2);
						IPlayable giveaway = stack.Playables[pick];
						giveaway.Controller = c.Opponent;
						giveaway[GameTag.CONTROLLER] = c.Opponent.PlayerId;
						Generic.AddHandPhase(c.Opponent, giveaway);
						Generic.AddHandPhase(c, stack.Playables[(pick + 1) % 2]);
					}),
					repeat: 2)
			}));
		}
	}
}
