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
		private static void Define_BOT_238p3(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------- HERO_POWER - WARRIOR
			// [BOT_238p3] KABOOM! (*) - COST:2
			// - Set: boomsday,
			// --------------------------------------------------------
			// Text: <b>Hero Power</b>
			//       Deal $1 damage to all enemies. Swaps each turn. @spelldmg
			// --------------------------------------------------------
			cards.Add("BOT_238p3", new CardDef(new Power
			{
				PowerTask = new DamageTask(1, EntityType.ENEMIES),
				Trigger = new Trigger(TriggerType.TURN_END)
				{
					SingleTask = SpecificTask.GetRandomDrBoomHeroPower
				}
			}));
		}
	}
}
