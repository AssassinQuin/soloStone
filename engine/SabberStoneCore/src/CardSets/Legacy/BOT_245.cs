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
		private static void Define_BOT_245(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- SPELL - SHAMAN
			// [BOT_245] The Storm Bringer - COST:7
			// - Set: boomsday, Rarity: legendary
			// --------------------------------------------------------
			// Text: Transform your minions into random <b>Legendary</b> minions.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// --------------------------------------------------------
			cards.Add("BOT_245", new CardDef(new Power
			{
				//PowerTask = ComplexTask.Create(
				//	new IncludeTask(EntityType.MINIONS),
				//	new FuncPlayablesTask(minions =>
				//	{
				//		if (minions.Count == 0)
				//			return null;

				//		IReadOnlyList<Card> legendaries = RandomCardTask.GetCardList(minions[0], CardType.MINION,
				//			rarity: Rarity.LEGENDARY);
				//		foreach (IPlayable p in minions)
				//			Generic.TransformBlock.Invoke(p.Controller, Util.Choose(legendaries), (Minion)p);

				//		minions[0].Game.OnRandomHappened(true);

				//		return null;
				//	}))
				PowerTask = new ChangeEntityTask(EntityType.MINIONS, CardType.MINION,
					rarity: Rarity.LEGENDARY,
					removeEnchantments: true)
			}));
		}
	}
}
