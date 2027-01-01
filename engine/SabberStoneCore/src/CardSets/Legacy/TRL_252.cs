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
		private static void Define_TRL_252(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - WARLOCK
			// [TRL_252] High Priestess Jeklik - COST:4 [ATK:3/HP:4]
			// - Set: troll, Rarity: legendary
			// --------------------------------------------------------
			// Text: [x]<b>Taunt</b>, <b>Lifesteal</b>
			//       When you discard this,
			//       add 2 copies of it to
			//       your hand.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - TAUNT = 1
			// - InvisibleDeathrattle = 1
			// - LIFESTEAL = 1
			// --------------------------------------------------------
			cards.Add("TRL_252", new CardDef(new Power
			{
				Trigger = TriggerBuilder.Type(TriggerType.DISCARD)
					.SetTask(new AddCardTo("TRL_252", EntityType.HAND, 2))
					.SetSource(TriggerSource.SELF)
					.SetActivation(TriggerActivation.HAND)
					.GetTrigger()

			}));
		}
	}
}
