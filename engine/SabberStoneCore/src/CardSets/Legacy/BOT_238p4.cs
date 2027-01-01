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
		private static void Define_BOT_238p4(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------- HERO_POWER - WARRIOR
			// [BOT_238p4] Delivery Drone (*) - COST:2
			// - Set: boomsday,
			// --------------------------------------------------------
			// Text: <b>Hero Power</b>
			//       <b>Discover</b> a Mech.
			//       Swaps_each_turn.
			// --------------------------------------------------------
			// PlayReq:
			// - REQ_HAND_NOT_FULL = 0
			// --------------------------------------------------------
			// RefTag:
			// - DISCOVER = 1
			// - GEARS = 1
			// --------------------------------------------------------
			cards.Add("BOT_238p4", new CardDef(new Dictionary<PlayReq, int>() {{PlayReq.REQ_HAND_NOT_FULL,0}}, new Power
			{
				PowerTask = new DiscoverTask(DiscoverType.MECHANICAL),
				Trigger = new Trigger(TriggerType.TURN_END)
				{
					SingleTask = SpecificTask.GetRandomDrBoomHeroPower
				}
			}));
		}
	}
}
