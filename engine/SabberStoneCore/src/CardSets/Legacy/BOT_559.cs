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
		private static void Define_BOT_559(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [BOT_559] Augmented Elekk - COST:3 [ATK:3/HP:4]
			// - Race: beast, Set: boomsday, Rarity: epic
			// --------------------------------------------------------
			// Text: Whenever you shuffle a card into a deck, shuffle in_an extra copy.
			// --------------------------------------------------------
			cards.Add("BOT_559", new CardDef(new Power
			{
				InfoCardId = "BOT_559e",
				Trigger = new Trigger(TriggerType.SHUFFLE_INTO_DECK)
				{
					TriggerSource = TriggerSource.FRIENDLY_EVENT_SOURCE,
					SingleTask = new CopyTask(EntityType.TARGET, Zone.DECK)
				}
			}));
		}
	}
}
