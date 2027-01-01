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
		private static void Define_BOT_434(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- MINION - DRUID
			// [BOT_434] Flobbidinous Floop - COST:4 [ATK:3/HP:4]
			// - Set: boomsday, Rarity: legendary
			// --------------------------------------------------------
			// Text: While in your hand, this is a 3/4 copy of the last minion you played.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// --------------------------------------------------------
			cards.Add("BOT_434", new CardDef(new Power
			{
				Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
				{
					TriggerActivation = TriggerActivation.HAND,
					TriggerSource = TriggerSource.MINIONS,
					SingleTask = ComplexTask.Create(
						new IncludeTask(EntityType.SOURCE),
						new IncludeTask(EntityType.TARGET, addFlag: true),
						new FuncPlayablesTask(list =>
						{
							IPlayable s = list[0];
							IPlayable t = list[1];
							Generic.ChangeEntityBlock.Invoke(s.Controller, s, t.Card, false);
							return null;
						}),
						new AddEnchantmentTask("BOT_434e", EntityType.SOURCE),
						new AddEnchantmentTask("BOT_434e2", EntityType.SOURCE))
				}
			}));
		}
	}
}
