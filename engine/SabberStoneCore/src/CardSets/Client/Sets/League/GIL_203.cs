using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 责难（GIL_203，2 费圣骑士法术）：「下个回合敌方法术的法力值消耗增加（5）点。」
    /// 附魔 GIL_203e（Rebuked）挂在施法者的对手身上，光环加的是对手的手牌。上游的生效窗口错了：
    /// 光环当场就生效、在施法者回合结束就撤（GIL_203e 的 RemoveTrigger 是「施法者对手的回合结束」，
    /// 即施法者的回合结束）。实战日志（2026-12-14，本机记录库 game-2026_12_14_19_14_53-03/-04/-05，
    /// 追踪表问题清单之外）给的窗口是：施法的当回合不生效（对方手牌原价），下个回合（被施法者的回合）
    /// 生效，那个回合结束回到原价——卡面「下个回合」就是这个意思，引擎当时是提前了一个阶段。
    /// 改法照实战：光环的条件加上「这张牌的主人是当前玩家」，移除条件用同一个（主人回合结束撤）。
    /// 出处：GIL_203 卡页（Hearthstone Wiki，2026-12-14 下载原页读过）和上面那份日志。
    /// GIL_203 在卡表里没有行（基文件的行与卡表一致），走基行文件登记，不带 Version。
    /// </summary>
    internal static partial class Rebuke
    {
        internal const int EnchantDbfId = 49205;

        // 附魔的主人是当前玩家：光环只在被施法者的回合生效，移除条件也在那个回合结束才满足（IsCurrentPlayer）。
        private static readonly SelfCondition OwnersTurn = SelfCondition.IsCurrentPlayer;

        [LeagueCard("GIL_203", 46621, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new AddEnchantmentTask("GIL_203e", EntityType.OP_CONTROLLER) };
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

	using System;
	using System.Collections.Generic;
	using System.Linq;
	using SabberStoneCore.Actions;
	using SabberStoneCore.Auras;
	using SabberStoneCore.Enchants;
	using SabberStoneCore.Conditions;
	using SabberStoneCore.Enums;
	using SabberStoneCore.Model;
	using SabberStoneCore.Model.Entities;
	using SabberStoneCore.Model.Zones;
	using SabberStoneCore.Tasks;
	using SabberStoneCore.Tasks.SimpleTasks;
	using SabberStoneCore.Triggers;
	using SabberStoneCore.src.Loader;

	// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

	public partial class GilneasCardsGen
	{
		private static void Define_GIL_203(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - PALADIN
			// [GIL_203] Rebuke - COST:2
			// - Set: gilneas, Rarity: common
			// --------------------------------------------------------
			// Text: Enemy spells cost (5) more next turn.
			// --------------------------------------------------------
			cards.Add("GIL_203", new CardDef(new Power
			{
				PowerTask = new AddEnchantmentTask("GIL_203e", EntityType.OP_CONTROLLER)
			}));
		}
	}
}
