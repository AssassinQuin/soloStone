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
using SabberStoneCore.Actions;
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
	public partial class BoomsdayCardsGen
	{
		private static void Define_BOT_406(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- WEAPON - WARRIOR
			// [BOT_406] Supercollider - COST:5 [ATK:1/HP:0]
			// - Set: boomsday, Rarity: epic
			// --------------------------------------------------------
			// Text: [x]After you attack a minion,
			//       force it to attack one
			//       of its neighbors.
			// --------------------------------------------------------
			// GameTag:
			// - DURABILITY = 3
			// - FINISH_ATTACK_SPELL_ON_DAMAGE = 1
			// --------------------------------------------------------
			cards.Add("BOT_406", new CardDef(new Power
			{
				Trigger = TriggerBuilder
					.Type(TriggerType.AFTER_ATTACK)
					.SetTask(ComplexTask.Create(
						new ConditionTask(EntityType.EVENT_TARGET, SelfCondition.IsDead),
						new FlagTask(false, ComplexTask.Create(
						new IncludeAdjacentTask(EntityType.EVENT_TARGET),
							new RandomTask(1, EntityType.STACK),
							new AttackTask(EntityType.EVENT_TARGET, EntityType.STACK)))))
					.SetSource(TriggerSource.HERO)
					.SetCondition(SelfCondition.IsEventTargetIs(CardType.MINION))
					.GetTrigger()

			}));
		}
	}
}
