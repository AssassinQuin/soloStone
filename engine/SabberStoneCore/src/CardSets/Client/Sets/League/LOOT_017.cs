using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 黑暗契约（LOOT_017）：狂野卡表这一版是「消灭一个友方随从。为你的英雄恢复 #8 点生命」。
    /// 自带的旧定义恢复 4 点（LootapaloozaCardsGen 的 CardDefs 行），数值已由基文件刷新写成卡表值；
    /// 行为照卡表文本写在这里，本文件就是这张卡唯一的行为（2026-12-21 双版本退役）。出牌条件在
    /// CardDefs 的登记里（REQ_FRIENDLY_TARGET 等），装在注册表那张上，这里不用再设。
    /// </summary>
    internal static class DarkPact
    {
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（指纹钉 45b2d702f02d）。
        [LeagueCard("LOOT_017", 43128, Version = "f61db62bae03", UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new DestroyTask(EntityType.TARGET),
                    new HealTask(8, EntityType.HERO))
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

	public static partial class LootapaloozaCardsGen
	{
		private static void Define_LOOT_017(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - WARLOCK
			// [LOOT_017] Dark Pact - COST:1
			// - Fac: alliance, Set: lootapalooza, Rarity: common
			// --------------------------------------------------------
			// Text: Destroy a friendly minion. Restore #4 Health to your hero.
			// --------------------------------------------------------
			// PlayReq:
			// - REQ_FRIENDLY_TARGET = 0
			// - REQ_TARGET_TO_PLAY = 0
			// - REQ_MINION_TARGET = 0
			// --------------------------------------------------------
			// RefTag:
			// - TAUNT = 1
			// --------------------------------------------------------
			cards.Add("LOOT_017", new CardDef(new Dictionary<PlayReq, int>() {{PlayReq.REQ_FRIENDLY_TARGET,0},{PlayReq.REQ_TARGET_TO_PLAY,0},{PlayReq.REQ_MINION_TARGET,0}}, new Power
			{
				PowerTask = ComplexTask.Create(
					new DestroyTask(EntityType.TARGET),
					new HealTask(4, EntityType.HERO))
			}));
		}
	}
}
