using SabberStoneCore.Enums;
using SabberStoneCore.Conditions;
using SabberStoneCore.Actions;
using SabberStoneCore.Triggers;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    // 狗头人幻术师（LOOT_412，dbf 45936）：3 费 3/5 中立稀有随从，卡表文本
    // 「亡语：从你的手牌中召唤一个随从，并将其属性值变为 1/1。」
    // 上游套件是旧文案「召唤一个 1/1 的复制」（RandomTask 后 CopyTask，原牌留在手里）；
    // 现卡面召的是手牌里那只本体：RandomTask 后走 SummonTask（SummonTask 自己把非战场实体
    // 先从手牌摘出，见任务内注释），再挂 LOOT_412e 的 1/1 附魔，和旧的定值附魔同一张。
    internal static class KoboldIllusionist
    {
        [LeagueCard("LOOT_412", 45936, Version = "6dd0b8bf6230", UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power
            {
                DeathrattleTask = ComplexTask.Create(
                    new IncludeTask(EntityType.HAND),
                    new FilterStackTask(SelfCondition.IsMinion),
                    new RandomTask(1, EntityType.STACK),
                    new SummonTask(SummonSide.DEATHRATTLE),
                    new AddEnchantmentTask("LOOT_412e", EntityType.STACK))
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
		private static void Define_LOOT_412(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- MINION - ROGUE
			// [LOOT_412] Kobold Illusionist - COST:4 [ATK:3/HP:3]
			// - Fac: alliance, Set: lootapalooza, Rarity: rare
			// --------------------------------------------------------
			// Text: <b>Deathrattle:</b> Summon a 1/1 copy of a minion from your hand.
			// --------------------------------------------------------
			// GameTag:
			// - DEATHRATTLE = 1
			// --------------------------------------------------------
			cards.Add("LOOT_412", new CardDef(new Power
			{
				DeathrattleTask = ComplexTask.Create(
					new IncludeTask(EntityType.HAND),
					new FilterStackTask(SelfCondition.IsMinion),
					new RandomTask(1, EntityType.STACK),
					new CopyTask(EntityType.STACK, Zone.PLAY, addToStack: true),
					new AddEnchantmentTask("LOOT_412e", EntityType.STACK))
			}));
		}
	}
}
