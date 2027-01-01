using SabberStoneCore.Conditions;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    // 香甜的灵力瓜（BOT_404，dbf 48524）：4 费德鲁伊史诗法术，卡表文本
    // 「从你的牌库中抽一张 7、8、9 和 10 费的随从牌。」
    // 上游套件只抽 7/8/9（buff 前的旧数值），卡面的 10 费那一段补上；某档没有对应随从时
    // DrawFromDeck 空过，四段互不影响。
    internal static class JuicyPsychmelon
    {
        [LeagueCard("BOT_404", 48524, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power
            {
                PowerTask = ComplexTask.Create(
                    ComplexTask.DrawFromDeck(1, SelfCondition.IsCost(7)),
                    ComplexTask.DrawFromDeck(1, SelfCondition.IsCost(8)),
                    ComplexTask.DrawFromDeck(1, SelfCondition.IsCost(9)),
                    ComplexTask.DrawFromDeck(1, SelfCondition.IsCost(10)))
            };
        }
    }
}

namespace SabberStoneCore.CardSets.Standard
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

	public partial class BoomsdayCardsGen
	{
		private static void Define_BOT_404(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ SPELL - DRUID
			// [BOT_404] Juicy Psychmelon - COST:4
			// - Set: boomsday, Rarity: epic
			// --------------------------------------------------------
			// Text: Draw a 7, 8, 9, and
			//       10-Cost minion
			//        from your deck.
			// --------------------------------------------------------
			cards.Add("BOT_404", new CardDef(new Power
			{
				PowerTask = ComplexTask.Create(
					ComplexTask.DrawFromDeck(1, SelfCondition.IsCost(7)),
					ComplexTask.DrawFromDeck(1, SelfCondition.IsCost(8)),
					ComplexTask.DrawFromDeck(1, SelfCondition.IsCost(9)))
			}));
		}
	}
}
