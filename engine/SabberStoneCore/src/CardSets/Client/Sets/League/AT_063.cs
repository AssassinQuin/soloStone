using SabberStoneCore.Enums;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    // 酸喉（AT_063，dbf 2633）：2 费 4/3 猎人传说随从，卡表文本「每当一个敌方随从受到伤害，便将其消灭。」
    // 上游套件把触发挂成「所有其他随从」（ALL_MINIONS_EXCEPT_SELF），己方随从受击也会被灭；
    // 卡面只说敌方：来源过滤改成 OP_MINIONS（Trigger.cs 按触发主人的对手判），消灭仍走事件目标。
    internal static class Acidmaw
    {
        [LeagueCard("AT_063", 2633, Version = "824d51625d8b", UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power
            {
                Trigger = TriggerBuilder
                    .Type(TriggerType.TAKE_DAMAGE)
                    .SetTask(new DestroyTask(EntityType.TARGET))
                    .SetSource(TriggerSource.OP_MINIONS)
                    .GetTrigger()
            };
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

	public partial class TgtCardsGen
	{
		private static void Define_AT_063(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- MINION - HUNTER
			// [AT_063] Acidmaw - COST:7 [ATK:4/HP:2]
			// - Race: beast, Set: tgt, Rarity: legendary
			// --------------------------------------------------------
			// Text: Whenever another minion takes damage, destroy it.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// --------------------------------------------------------
			cards.Add("AT_063", new CardDef(new Power
			{
				Trigger = TriggerBuilder
					.Type(TriggerType.TAKE_DAMAGE)
					.SetTask(new DestroyTask(EntityType.TARGET))
					.SetSource(TriggerSource.ALL_MINIONS_EXCEPT_SELF)
					.GetTrigger()
			}));
		}
	}
}
