using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class LostCityQuestRewards
    {
        [LeagueCard("UNG_942t", 41498, StandardModule = true, UsesLegacy = true)]
        internal static void Megafin(Card card)
        {
            Supported(card);
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
                while (!c.HandZone.IsFull)
                {
                    var chosen = ctx.PickRandomCard(Murlocs(), recipeDbfId: 41498);
                    if (chosen == null) break;
                    ctx.AddToHand(chosen.Id);
                }
            }) };
        }
    }
}

namespace SabberStoneCore.CardSets
{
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

	public partial class UngoroCardsGen
	{
		private static void Define_UNG_942t(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- MINION - SHAMAN
			// [UNG_942t] Megafin (*) - COST:5 [ATK:8/HP:8]
			// - Race: murloc, Set: ungoro,
			// --------------------------------------------------------
			// Text: <b>Battlecry:</b> Fill your hand with random Murlocs.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("UNG_942t", new CardDef(new Power
			{
				PowerTask = new EnqueueTask(10, ComplexTask.Create(
					new ConditionTask(EntityType.SOURCE, SelfCondition.IsHandFull),
					new FlagTask(false, ComplexTask.Create(
						new RandomMinionTask(GameTag.CARDRACE, (int)Race.MURLOC),
						new AddStackTo(EntityType.HAND)))))
			}));
		}
	}
}
