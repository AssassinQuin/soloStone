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
		private static void Define_AT_002(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------- SPELL - MAGE
			// [AT_002] Effigy - COST:3
			// - Set: tgt, Rarity: rare
			// --------------------------------------------------------
			// Text: <b>Secret:</b> When a friendly minion dies, summon a random minion with the same Cost.
			// --------------------------------------------------------
			// GameTag:
			// - SECRET = 1
			// --------------------------------------------------------
			cards.Add("AT_002", new CardDef(new Power
			{
				Trigger = TriggerBuilder
					.Type(TriggerType.DEATH)
					// The Secret is revealed and spent before the random pick: a Cost with no minion must not leave it armed.
					.SetTask(StateTaskList.Chain(
						new GetGameTagTask(GameTag.COST, EntityType.TARGET),
						new SetGameTagTask(GameTag.REVEALED, 1, EntityType.SOURCE),
						new MoveToGraveYard(EntityType.SOURCE),
						new RandomMinionNumberTask(GameTag.COST),
						new SummonTask()))
					.SetSource(TriggerSource.FRIENDLY)
					.GetTrigger()
			}));
		}
	}
}
