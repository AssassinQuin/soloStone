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
		private static void Define_ICC_314t1(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------- WEAPON - DEATHKNIGHT
			// [ICC_314t1] Frostmourne (*) - COST:7 [ATK:5/HP:0]
			// - Set: icecrown,
			// --------------------------------------------------------
			// Text: <b>Deathrattle:</b> Summon every minion killed by this weapon.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - DURABILITY = 3
			// - DEATHRATTLE = 1
			// --------------------------------------------------------
			cards.Add("ICC_314t1", new CardDef(new Power
			{
				Trigger = new Trigger(TriggerType.AFTER_ATTACK)
				{
					TriggerSource = TriggerSource.HERO,
					Condition = SelfCondition.IsDefenderDead,
					SingleTask = ComplexTask.Create(
						new ConditionTask(EntityType.EVENT_TARGET, SelfCondition.IsMinion),
						new FlagTask(true, ComplexTask.Create(
						new GetGameTagTask(GameTag.ENTITY_ID, EntityType.EVENT_TARGET),
						new AddEnchantmentTask("ICC_314t1e", EntityType.SOURCE, false, true))))
				}
			}));
		}
	}
}
