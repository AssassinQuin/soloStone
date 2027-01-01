using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 玉莲帮刺客（CFM_634，Lotus Assassin，dbf 40441）的潜行是卡表修正：基础卡文件这一版没带 STEALTH 标签
    /// （卡表 HearthstoneJSON 的 mechanics 里有），行为仍在自带的 GangsCardsGen（攻击杀死随从后重新潜行）。
    /// 这张卡没有卡表行（不在 wild.json，基文件的行也未经刷新——潜行由这里声明），所以走基行文件（无 Version）
    /// 配在注册表那张上——潜行本来就该对所有对局生效。证明：tests/league/Cards/CFM_634.cs。
    /// </summary>
    internal static class LotusAssassin
    {
        [LeagueCard("CFM_634", 40441, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Stealth = true;
            card.Tags[GameTag.STEALTH] = 1;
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
		private static void Define_CFM_634(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- MINION - ROGUE
			// [CFM_634] Lotus Assassin - COST:5 [ATK:5/HP:5]
			// - Set: gangs, Rarity: epic
			// --------------------------------------------------------
			// Text: <b>Stealth</b>. Whenever this attacks and kills a minion, gain <b>Stealth</b>.
			// --------------------------------------------------------
			// GameTag:
			// - STEALTH = 1
			// --------------------------------------------------------
			cards.Add("CFM_634", new CardDef(new Power
			{
				Trigger = new Trigger(TriggerType.AFTER_ATTACK)
				{
					TriggerSource = TriggerSource.SELF,
					//Condition = new SelfCondition(p => p.Game.IdEntityDic[p.Game.ProposedDefender].ToBeDestroyed),
					Condition = SelfCondition.IsDefenderDead,
					SingleTask = new SetGameTagTask(GameTag.STEALTH, 1, EntityType.SOURCE)
				}
			}));
		}
	}
}
