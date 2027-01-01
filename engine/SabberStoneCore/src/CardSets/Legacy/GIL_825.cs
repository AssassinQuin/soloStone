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

using System;
using System.Collections.Generic;
using System.Linq;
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
	public partial class GilneasCardsGen
	{
		private static void Define_GIL_825(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - WARLOCK
			// [GIL_825] Lord Godfrey - COST:7 [ATK:4/HP:4]
			// - Set: gilneas, Rarity: legendary
			// --------------------------------------------------------
			// Text: [x]<b>Battlecry:</b> Deal 2 damage to
			//       all other minions. If any die,
			//       repeat this <b>Battlecry</b>.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("GIL_825", new CardDef(new Power
			{
				// TODO Test: Lord Godfrey_GIL_825
				PowerTask = new CustomTask((g, c, s, t, stack) =>
				{
					// Godfrey has 14 waves per Battlecry; retain queued repeats so damage reactions settle between waves.
					int waves = 0;
					ISimpleTask wave = null;
					wave = new CustomTask((game, controller, source, target, unused) =>
					{
						game.DeathProcessingAndAuraUpdate();
						new DamageTask(2, EntityType.ALLMINIONS_NOSOURCE).Process(game, controller, source, target);
						if (++waves < ComplexTask.DeathTriggeredDamageWaveLimit && game.DeadMinions.Count > 0)
							game.TaskQueue.Enqueue(wave, controller, source, target, separateActivation: true);
					});
					wave.Process(g, c, s, t, stack);
				})
			}));
		}
	}
}
