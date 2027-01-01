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
		private static void Define_AT_127(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [AT_127] Nexus-Champion Saraad - COST:5 [ATK:4/HP:5]
			// - Set: tgt, Rarity: legendary
			// --------------------------------------------------------
			// Text: <b>Inspire:</b> Add a random spell to your hand.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - INSPIRE = 1
			// --------------------------------------------------------
			cards.Add("AT_127", new CardDef(new Power
			{
				Trigger = new Trigger(TriggerType.INSPIRE)
				{
					SingleTask = ComplexTask.Create(
						new RandomCardTask(CardType.SPELL, CardClass.INVALID),
						new AddStackTo(EntityType.HAND))
				}
			}));
		}
	}
}
