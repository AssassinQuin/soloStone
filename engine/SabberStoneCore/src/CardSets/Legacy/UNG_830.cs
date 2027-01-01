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

namespace SabberStoneCore.CardSets
{
	public partial class UngoroCardsGen
	{
		private static void Define_UNG_830(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - WARLOCK
			// [UNG_830] Cruel Dinomancer - COST:6 [ATK:5/HP:5]
			// - Fac: neutral, Set: ungoro, Rarity: rare
			// --------------------------------------------------------
			// Text: [x]<b>Deathrattle:</b> Summon a
			//       random minion you
			//       discarded this game.
			// --------------------------------------------------------
			// GameTag:
			// - DEATHRATTLE = 1
			// --------------------------------------------------------
			cards.Add("UNG_830", new CardDef(new Power
			{
				DeathrattleTask = ComplexTask.Create(
					new IncludeTask(EntityType.SOURCE),
					new FuncPlayablesTask(p =>
					{
						Controller c = p[0].Controller;
						if (c.DiscardedEntities.Count == 0)
							return new List<IPlayable>(0);
						var minions = new List<IPlayable>(c.DiscardedEntities.Count);
						c.DiscardedEntities.ForEach(q =>
						{
							if (c.Game.IdEntityDic[q] is Minion m)
								minions.Add(m);
						});
						return minions.Count > 0
							? new List<IPlayable> { Entity.FromCard(c, minions.Choose(c.Game.Random).Card) }
							: new List<IPlayable>(0);
					}),
					new SummonTask())
			}));
		}
	}
}
