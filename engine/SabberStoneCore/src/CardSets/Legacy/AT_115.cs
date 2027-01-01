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
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.src.Loader;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets
{
	public partial class TgtCardsGen
	{
		private static void Define_AT_115(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [AT_115] Fencing Coach - COST:3 [ATK:2/HP:2]
			// - Set: tgt, Rarity: rare
			// --------------------------------------------------------
			// Text: <b>Battlecry:</b> The next time you use your Hero Power, it costs (2) less.
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// --------------------------------------------------------
			// PlayReq:
			// - REQ_MINION_TARGET = 0
			// --------------------------------------------------------
			cards.Add("AT_115", new CardDef(new Power
			{
				// 37.0: a Battlecry with no target; the discount is a controller-scoped next-Hero-Power rule with a
				// presentation enchantment on the controller, so replacing the Hero Power (Finley, Justicar) keeps it;
				// the rule's next use consumes both (CostRules.ConsumeRules retires the enchantment).
				InfoCardId = "AT_115e",
				PowerTask = new CustomTask((g, c, s, t, stack) => {
					var actor = Enchantment.GetInstance(c, (IPlayable)s, c, Cards.FromId("AT_115e"));
					SabberStoneCore.Actions.CostRules.AddNextHeroPowerRule(c, reduction: 2, enchantmentId: actor.Id);
				})
			}));
		}
	}
}
