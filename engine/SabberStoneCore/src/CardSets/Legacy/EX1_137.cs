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
	public partial class Expert1CardsGen
	{
		private static void Define_EX1_137(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ SPELL - ROGUE
			// [EX1_137] Headcrack - COST:3
			// - Fac: neutral, Set: expert1, Rarity: rare
			// --------------------------------------------------------
			// Text: Deal $2 damage to the enemy hero. <b>Combo:</b> Return this to your hand next turn. @spelldmg
			// --------------------------------------------------------
			// GameTag:
			// - COMBO = 1
			// --------------------------------------------------------
			cards.Add("EX1_137", new CardDef(new Power
			{
				PowerTask = new DamageTask(2, EntityType.OP_HERO, true),
				ComboTask = ComplexTask.Create(
					new DamageTask(2, EntityType.OP_HERO, true),
					new SetGameTagTask(GameTag.HEADCRACK_COMBO, 1, EntityType.SOURCE)),
				Trigger = new Trigger(TriggerType.TURN_END)
				{
					SingleTask = ComplexTask.Create(
						new ConditionTask(EntityType.SOURCE, SelfCondition.IsTagValue(GameTag.HEADCRACK_COMBO, 1)),
						new FlagTask(true, ComplexTask.Create(
							new IncludeTask(EntityType.SOURCE),
							new FuncPlayablesTask(p =>
							{
								IPlayable source = p[0];
								source.Zone.Remove(source);
								source[GameTag.HEADCRACK_COMBO] = 0;
								return p;
							}),
							new AddStackTo(EntityType.HAND)))),
					RemoveAfterTriggered = true
				}
			}));
		}
	}
}
