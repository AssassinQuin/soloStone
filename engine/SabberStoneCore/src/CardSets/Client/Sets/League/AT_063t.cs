using SabberStoneCore.Enums;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    // 恐鳞（AT_063t，dbf 2634）：2 费 4/3 猎人传说随从，卡表文本「在你的回合结束时，对所有敌人造成 1 点伤害。」
    // 上游套件打的是「所有其他随从」（ALLMINIONS_NOSOURCE），己方随从也挨打；卡面只说敌人，
    // 目标改成 EntityType.ENEMIES（对方的随从和英雄），回合结束触发照旧（Drakkari 双发照常生效）。
    internal static class Dreadscale
    {
        [LeagueCard("AT_063t", 2634, Version = "a880194f0510", UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power
            {
                Trigger = TriggerBuilder
                    .Type(TriggerType.TURN_END)
                    .SetTask(new DamageTask(1, EntityType.ENEMIES))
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
		private static void Define_AT_063t(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- MINION - HUNTER
			// [AT_063t] Dreadscale - COST:3 [ATK:4/HP:2]
			// - Race: beast, Set: tgt, Rarity: legendary
			// --------------------------------------------------------
			// Text: At the end of your turn, deal 1 damage to all other minions.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// --------------------------------------------------------
			cards.Add("AT_063t", new CardDef(new Power
			{
				Trigger = TriggerBuilder
					.Type(TriggerType.TURN_END)
					.SetTask(new DamageTask(1, EntityType.ALLMINIONS_NOSOURCE))
					.GetTrigger()
			}));
		}
	}
}
