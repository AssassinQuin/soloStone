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
using System.Linq;
using System.Collections.Generic;
using System.Xml.Linq;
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
	public partial class TrollCardsGen
	{
		private static void Define_TRL_516(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [TRL_516] Gurubashi Offering - COST:1 [ATK:0/HP:2]
			// - Set: troll, Rarity: epic
			// --------------------------------------------------------
			// Text: At the start of your turn, destroy this and gain 8_Armor.
			// --------------------------------------------------------
			// GameTag:
			// - 886 = 1
			// --------------------------------------------------------
			cards.Add("TRL_516", new CardDef(new Power
			{
				Trigger = TriggerBuilder.Type(TriggerType.TURN_START)
					.SetTask(ComplexTask.Create(
						new DestroyTask(EntityType.SOURCE),
						new ArmorTask(8)))
			}));
		}
	}
}
