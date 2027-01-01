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
using System.Linq;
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
	public partial class Expert1CardsGen
	{
		private static void Define_EX1_182(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ SPELL - ROGUE
			// [EX1_182] Pilfer - COST:1
			// - Set: expert1, Rarity: common
			// --------------------------------------------------------
			cards.Add("EX1_182", new CardDef(new Power
			{
				PowerTask = ComplexTask.Create(
					new CustomTask((game, controller, source, target, stack) =>
					{
						var pool = Cards.RandomPool(game, PoolDestination.Hand, source);
						stack.Playables = System.Array.Empty<IPlayable>();
						if (pool.Legacy)
						{
							new RandomCardTask(EntityType.OP_HERO).Process(game, controller, source, target, stack);
							return;
						}
						var eligible = pool.WithoutSource(pool.All.Where(card => !pool.InClass(card, controller.HeroClass)
							&& !pool.InClass(card, CardClass.NEUTRAL) && !card.IsQuest).ToArray(), source);
						if (eligible.Count == 0) return;
						stack.Playables = new[] { Entity.FromCard(controller, eligible.Choose(game.Random)) };
						game.OnRandomHappened(true);
					}),
					new AddStackTo(EntityType.HAND))
			}));
		}
	}
}
