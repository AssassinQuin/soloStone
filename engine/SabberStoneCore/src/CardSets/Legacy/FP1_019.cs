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
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Zones;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;

namespace SabberStoneCore.CardSets
{
	public partial class NaxxCardsGen
	{
		private static void Define_FP1_019(Dictionary<string, CardDef> cards)
		{
			// ------------------------------------------ SPELL - DRUID
			// [FP1_019] Poison Seeds - COST:4
			// - Set: naxx, Rarity: common
			// --------------------------------------------------------
			// Text: Destroy all minions and summon 2/2 Treants to replace them.
			// --------------------------------------------------------
			cards.Add("FP1_019", new CardDef(new Power
			{
				// Each side summons independently: EnqueueNumberTask stops a plain chain when its count is zero,
				// so a zero on one side must not stop the other side's Treants (#274). A nested chain always reports
				// COMPLETE, which keeps the outer chain running.
				PowerTask = ComplexTask.Create(
					new CountTask(EntityType.MINIONS),
					new CountTask(EntityType.OP_MINIONS, 1),
					new DestroyTask(EntityType.ALLMINIONS, true),
					ComplexTask.Create(new EnqueueNumberTask(new SummonTask("FP1_019t"))),
					new MathMultiplyTask(0),
					new MathNumberIndexTask(0, 1, MathOperation.ADD),
					ComplexTask.Create(new EnqueueNumberTask(new SummonOpTask("FP1_019t"))))
			}));
		}
	}
}
