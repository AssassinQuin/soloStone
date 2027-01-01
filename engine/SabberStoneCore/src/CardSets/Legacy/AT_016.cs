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
		private static void Define_AT_016(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- SPELL - PRIEST
			// [AT_016] Confuse - COST:2
			// - Set: tgt, Rarity: epic
			// --------------------------------------------------------
			// Text: Swap the Attack and Health of all minions.
			// --------------------------------------------------------
			cards.Add("AT_016", new CardDef(new Power
			{
				PowerTask = ComplexTask.Create(
					new FuncNumberTask(p => {
						if (p.Game.History) p.Game.PowerHistory.TargetRange(IncludeTask.GetEntities(EntityType.ALLMINIONS, p.Controller, p, null, null));
						return 0;
					}),
					new SwapAttackHealthTask(EntityType.ALLMINIONS, "AT_016e"))
			}));
		}
	}
}
