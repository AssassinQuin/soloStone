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
		private static void Define_ICC_827e(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------ ENCHANTMENT - ROGUE
			// [ICC_827e] Shadow Reflection (*) - COST:0
			// - Set: icecrown,
			// --------------------------------------------------------
			// Text: Always copy your last played card.
			// --------------------------------------------------------
			cards.Add("ICC_827e", new CardDef(new Power
			{
				Enchant = new Enchant(GameTag.VALEERASHADOW, EffectOperator.SET, 1)
				{
					RemoveWhenPlayed = true
				},
				Trigger = new MultiTrigger(
					new Trigger(TriggerType.PLAY_CARD)
					{
						SingleTask = SpecificTask.ShadowReflection
					},
					new Trigger(TriggerType.TURN_END)
					{
						SingleTask = ComplexTask.Create(
							RemoveEnchantmentTask.Task,
							new MoveToSetaside(EntityType.TARGET))
					})

				// Trigger 1 : PlayCard => ChangeEntity
				// Trigger 2 : PlayCard => Self? => Dispose
				// Trigger 3 : EndTurn => RemoveEnchantment, MoveToSetaside
			}));
		}
	}
}
