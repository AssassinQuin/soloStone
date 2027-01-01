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
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;

// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets
{
	public static partial class IcecrownCardsGen
	{
		private static void Define_ICC_041(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - WARLOCK
			// [ICC_041] Defile - COST:2
			// - Set: icecrown, Rarity: rare
			// --------------------------------------------------------
			// Text: Deal $1 damage to all minions. If any die, cast this again. @spelldmg
			// --------------------------------------------------------
			const GameTag defileWaves = (GameTag)31060;
			cards.Add("ICC_041", new CardDef(new Power
			{
				PowerTask = ComplexTask.RecursiveTask(
					new ConditionTask(EntityType.SOURCE, new SelfCondition(p =>
					{
						// 14 total waves (C: wiki.gg/wiki/Defile; independent E tests: HearthPwn 199710).
						int waves = p[defileWaves] + 1;
						if (waves < ComplexTask.DeathTriggeredDamageWaveLimit && p.Game.DeadMinions.Count > 0)
						{
							p.NativeTags[defileWaves] = waves;
							// The native POWER blocks can finish before their hits have read visibly.
							// Hold this wave before the next block starts with its death processing.
							if (p.Game.History)
								p.Game.PowerHistory.Add(new PowerHistoryMetaData
								{
									Type = MetaDataType.ARTIFICIAL_PAUSE,
									Data = 350,
									Info = new List<int>()
								});
							return true;
						}
						// Clone-safe private state lasts only through this invocation, including effect casts.
						p.NativeTags.Remove(defileWaves);
						return false;
					})),
					new FuncNumberTask(p =>
					{
						p.Game.DeathProcessingAndAuraUpdate();
						return 0;
					}),
					new DamageTask(1, EntityType.ALLMINIONS, true))
			}));
		}
	}
}
