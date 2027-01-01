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
        [LeagueCard("UNG_954t1", 41946, StandardModule = true, UsesLegacy = true)]
        internal static void Galvadon(Card card)
        {
            Supported(card); card.SetPrintedStats(8, 8);
            var choose = new DiscoverThenContinueTask((g, c, s, stack) =>
                AshalonRidgeGuardian.Adaptations.ChooseNElements(3, g.Random).Select(Cards.FromId).ToArray());
            var apply = new CustomTask((g, c, s, t, stack) => {
                if (s is Minion minion && minion.Zone == c.BoardZone)
                    Generic.AddEnchantmentBlock(g, Cards.FromId(stack.Playables.Single().Card.Id + "e"), minion, minion);
            });
            card.Power = new Power { PowerTask = new DecisionBattlecryTask("client/UNG_954t1/v1",
                choose, apply, choose, apply, choose, apply, choose, apply, choose, apply) };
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
		private static void Define_UNG_954t1(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - PALADIN
			// [UNG_954t1] Galvadon (*) - COST:5 [ATK:5/HP:5]
			// - Race: beast, Set: ungoro,
			// --------------------------------------------------------
			// Text: <b>Battlecry:</b> <b>Adapt</b> 5 times.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - BATTLECRY = 1
			// --------------------------------------------------------
			// RefTag:
			// - ADAPT = 1
			// --------------------------------------------------------
			cards.Add("UNG_954t1", new CardDef(new Power
			{
				PowerTask = new EnqueueTask(5, new AdaptTask(EntityType.SOURCE))
			}));
		}
	}
}
