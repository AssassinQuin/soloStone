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
		private static void Define_AT_008(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ MINION - MAGE
			// [AT_008] Coldarra Drake - COST:6 [ATK:6/HP:6]
			// - Race: dragon, Set: tgt, Rarity: epic
			// --------------------------------------------------------
			// Text: You can use your Hero Power any number of times.
			// --------------------------------------------------------
			cards.Add("AT_008", new CardDef(new Power
			{
				// TODO [AT_008] Coldarra Drake && Test: Coldarra Drake_AT_008
				Trigger = TriggerBuilder
					.Type(TriggerType.INSPIRE)
					.SetTask(new SetGameTagTask(GameTag.EXHAUSTED, 0, EntityType.HERO_POWER))
					.GetTrigger()
			}));
		}
	}
}
