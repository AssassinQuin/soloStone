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
        [LeagueCard("UNG_028t", 41167, StandardModule = true, UsesLegacy = true)]
        internal static void TimeWarp(Card card)
        {
            Supported(card);
            card.Text = "Take an extra turn.\n<i>(Once per game)</i>";
            card.Tags[GameTag.SPELL_SCHOOL] = 1;
            card.Power = new Power { PowerTask = StateTaskList.Chain(new CustomTask((g, c, s, t, stack) => {
                stack.Flag = c[(GameTag)33066] == 0;
                if (stack.Flag) c[(GameTag)33066] = 1;
            }), new FlagTask(true, new ExtraTurnEffectTask())) };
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
		private static void Define_UNG_028t(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------- SPELL - MAGE
			// [UNG_028t] Time Warp (*) - COST:5
			// - Set: ungoro,
			// --------------------------------------------------------
			// Text: Take an extra turn.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// --------------------------------------------------------
			cards.Add("UNG_028t", new CardDef(new Power
			{
				PowerTask = new ExtraTurnEffectTask()
			}));
		}
	}
}
