using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 大灾变（LOOT_417）：狂野卡表这一版是「消灭所有随从。随机弃两张牌。」（自带的旧定义是弃掉整手牌，
    /// 见 LootapaloozaCardsGen 的 CardDefs 行），数值已由基文件刷新写成卡表值；行为照卡表文本写在这里，
    /// 本文件就是这张卡唯一的行为（2026-12-21 双版本退役）。这张卡没有出牌条件。
    /// 先消灭再弃牌：弃掉的可能是炉底燃料、古尔丹之手，它们触发的抽牌在消灭之后结算。
    /// </summary>
    internal static class Cataclysm
    {
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（指纹钉 b0caf196a836）。
        [LeagueCard("LOOT_417", 46286, Version = "2a5bc5544a02", UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new DestroyTask(EntityType.ALLMINIONS),
                    ComplexTask.DiscardRandomCard(2))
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
		private static void Define_LOOT_417(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - WARLOCK
			// [LOOT_417] Cataclysm - COST:4
			// - Set: lootapalooza, Rarity: epic
			// --------------------------------------------------------
			// Text: Destroy all minions. Discard your hand.
			// --------------------------------------------------------
			// GameTag:
			// - 890 = 10
			// --------------------------------------------------------
			cards.Add("LOOT_417", new CardDef(new Power
			{
				PowerTask = ComplexTask.Create(
					new DestroyTask(EntityType.ALLMINIONS),
					new DiscardTask(EntityType.HAND))
			}));
		}
	}
}
