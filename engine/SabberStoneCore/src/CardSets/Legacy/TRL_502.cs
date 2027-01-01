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
		private static void Define_TRL_502(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- MINION - PRIEST
			// [TRL_502] Spirit of the Dead - COST:1 [ATK:0/HP:3]
			// - Set: troll, Rarity: rare
			// --------------------------------------------------------
			// Text: [x]<b>Stealth</b> for 1 turn.
			//       After a friendly minion dies,
			//       shuffle a 1-Cost copy of it
			//       into your deck.
			// --------------------------------------------------------
			// GameTag:
			// - STEALTH = 1
			// --------------------------------------------------------
			cards.Add("TRL_502", new CardDef(new Power
			{
				Trigger = TriggerLibrary.SpiritTrigger(TriggerBuilder.Type(TriggerType.DEATH)
					.SetTask(ComplexTask.Create(
						new CopyTask(EntityType.TARGET, Zone.DECK, addToStack: true),
						new AddEnchantmentTask("TRL_502e", EntityType.STACK)))
					.SetSource(TriggerSource.FRIENDLY)
					.GetTrigger())
			}));
		}
	}
}
