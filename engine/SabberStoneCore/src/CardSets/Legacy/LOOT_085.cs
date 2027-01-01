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
using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Zones;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;
// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets
{
	public static partial class LootapaloozaCardsGen
	{
		private static void Define_LOOT_085(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- WEAPON - HUNTER
			// [LOOT_085] Rhok'delar - COST:7 [ATK:4/HP:0]
			// - Set: lootapalooza, Rarity: legendary
			// --------------------------------------------------------
			// Text: <b>Battlecry:</b> If your deck has no minions, fill your_hand with Hunter_spells.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - DURABILITY = 2
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("LOOT_085", new CardDef(new Power
			{
				PowerTask = ComplexTask.Create(
					new ConditionTask(EntityType.SOURCE, SelfCondition.HasNoMinionInDeck),
					new FlagTask(true, ComplexTask.Create(
						new FuncNumberTask(p => p.Controller.HandZone.Count),
						new MathNumberIndexTask(0, 1, MathOperation.ADD, 1),
						new FuncNumberTask(new Func<IPlayable, int>(p => p.Controller.HandZone.Capacity)),
						new MathNumberIndexTask(0, 1, MathOperation.SUB),
						new EnqueueNumberTask(
							ComplexTask.Create(
								new RandomCardTask(CardType.SPELL, CardClass.HUNTER),
								new AddStackTo(EntityType.HAND))))))
			}));
		}
	}
}
