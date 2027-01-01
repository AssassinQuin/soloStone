// 海盗帕奇斯（CFM_637）的冲锋卡表修正：基行文件（无 Version），配在 GangsCardsGen 的注册上。
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 海盗帕奇斯（CFM_637，Patches the Pirate，dbf 40465）的冲锋是卡表修正：基础卡文件这一版没带 CHARGE 标签
    /// （卡表 HearthstoneJSON 的 GameTag 里有 CHARGE），行为仍在自带的 GangsCardsGen（打出海盗后从牌库召唤）。
    /// 这张卡没有卡表行，走基行文件（无 Version）配在注册表那张上。证明：tests/league/Cards/CFM_637.cs。
    /// </summary>
    internal static class PatchesThePirateCard
    {
        [LeagueCard("CFM_637", 40465, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.SetPrintedCharge(true);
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
	using SabberStoneCore.Auras;
	using SabberStoneCore.Enchants;
	using SabberStoneCore.Conditions;
	using SabberStoneCore.Enums;
	using SabberStoneCore.Model.Entities;
	using SabberStoneCore.Tasks;
	using SabberStoneCore.Tasks.SimpleTasks;
	using SabberStoneCore.Triggers;
	using SabberStoneCore.src.Loader;

	// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

	public partial class GangsCardsGen
	{
		private static void Define_CFM_637(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [CFM_637] Patches the Pirate - COST:1 [ATK:1/HP:1]
			// - Race: pirate, Set: gangs, Rarity: legendary
			// --------------------------------------------------------
			// Text: [x]<b>Charge</b>
			//       After you play a Pirate,
			//       summon this minion
			//       from your deck.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - CHARGE = 1
			// --------------------------------------------------------
			cards.Add("CFM_637", new CardDef(new Power
			{
				Trigger = new Trigger(TriggerType.PLAY_MINION)
				{
					TriggerActivation = TriggerActivation.DECK,
					TriggerSource = TriggerSource.FRIENDLY,
					Condition = SelfCondition.IsRace(Race.PIRATE),
					SingleTask = SpecificTask.PatchesThePirate
				}
			}));
		}
	}
}
