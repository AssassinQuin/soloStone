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
		private static void Define_BOT_424(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [BOT_424] Mecha'thun - COST:10 [ATK:10/HP:10]
			// - Race: mechanical, Set: boomsday, Rarity: legendary
			// --------------------------------------------------------
			// Text: [x]<b>Deathrattle:</b> If you have no
			//       cards in your deck, hand,
			//       and battlefield, destroy
			//       the enemy hero.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - DEATHRATTLE = 1
			// --------------------------------------------------------
			cards.Add("BOT_424", new CardDef(new Power
			{
				DeathrattleTask = ComplexTask.Create(
					new ConditionTask(EntityType.SOURCE,
						SelfCondition.IsZoneCount(Zone.DECK, 0),
						SelfCondition.IsZoneCount(Zone.HAND, 0),
						SelfCondition.IsZoneCount(Zone.PLAY, 0)),
					new FlagTask(true,
						new DestroyTask(EntityType.OP_HERO, true)))
			}));
		}
	}
}
