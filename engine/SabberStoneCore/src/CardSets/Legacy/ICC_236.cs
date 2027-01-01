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
		private static void Define_ICC_236(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- WEAPON - SHAMAN
			// [ICC_236] Ice Breaker - COST:3 [ATK:1/HP:0]
			// - Set: icecrown, Rarity: rare
			// --------------------------------------------------------
			// Text: Destroy any <b>Frozen</b> minion damaged by_this.
			// --------------------------------------------------------
			// GameTag:
			// - DURABILITY = 3
			// --------------------------------------------------------
			// RefTag:
			// - FREEZE = 1
			// --------------------------------------------------------
			cards.Add("ICC_236", new CardDef(new Power
			{
				// TODO: Should change all similar effects
				// Actual log says the source of damage is the equipped weapon, not hero
				//Trigger = new Trigger(TriggerType.DEAL_DAMAGE)
				//{
				//	TriggerSource = TriggerSource.HERO,
				//	// Don't like this condtion too... should make fields for proposed entities?
				//	Condition = new SelfCondition(p =>
				//	{
				//		IPlayable target = p.Game.IdEntityDic[p.Game.ProposedDefender];
				//		return target[GameTag.FROZEN] > 0;
				//	}),
				//	SingleTask = ComplexTask.Create(
				//		new IncludeTask(EntityType.SOURCE),
				//		new FuncPlayablesTask(p =>
				//			new List<IPlayable> { p[0].Game.IdEntityDic[p[0].Game.ProposedDefender]}),
				//		new DestroyTask(EntityType.STACK))
				//}
				Trigger = new Trigger(TriggerType.DEAL_DAMAGE)
				{
					TriggerSource = TriggerSource.HERO,
					Condition = new SelfCondition(p => p.Game.CurrentEventData.EventTarget[GameTag.FROZEN] > 0),
					SingleTask = new DestroyTask(EntityType.EVENT_TARGET)
				}
			}));
		}
	}
}
