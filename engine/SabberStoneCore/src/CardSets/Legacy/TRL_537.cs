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
		private static void Define_TRL_537(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [TRL_537] Da Undatakah - COST:8 [ATK:8/HP:5]
			// - Set: troll, Rarity: legendary
			// --------------------------------------------------------
			// Text: [x]<b>Battlecry:</b> Gain the
			//       <b>Deathrattle</b> effects of
			//       3 friendly minions that
			//       died this game.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - BATTLECRY = 1
			// --------------------------------------------------------
			// RefTag:
			// - DEATHRATTLE = 1
			// --------------------------------------------------------
			cards.Add("TRL_537", new CardDef(new Power
			{
				PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    Card enchantment = Cards.FromId("TRL_537e");
                    foreach (var death in ComplexTask.PickDeathrattles(c, 3,
                        death => death.Definition.ReadDefinition().Power?.DeathrattleTask != null))
                        Generic.AddEnchantmentBlock(g, enchantment, (IPlayable)s, s, 0, 0,
                            capturedCard: death.Definition.ReadDefinition());
                })
			}) { Configure = card => card.ConsumesHistory = true });
		}
	}
}
