// ULD_177 的联赛单卡行为文件：[LeagueCard] 反射自动注册，挂钩点见 LeagueCardAttribute。
﻿using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 八爪巨怪（ULD_177，dbf 54147）：8 费 8/8 的中立传说随从，野兽。卡表文本「亡语：抽八张牌。」
    /// 规则出处（Hearthstone Wiki 的 Octosari 页，2026-12-14 下载原页读过）：卡面「Deathrattle: Draw 8 cards.」；补丁记录里卡面的
    /// 最后一条改动是「Patch 15.0.0.32708 (2019-08-01): Added.」（之后只有画师变了）；页面没有备注一节。
    /// 定义在引擎自带的卡牌文件里，数值和卡表一致，所以联赛没有它的行、没有指纹可钉：挂无版本 [LeagueCard] 自动注册。
    /// 抽牌走引擎自己的 DrawTask：手牌满了烧牌，牌库空了吃疲劳。
    /// </summary>
    internal static class Octosari
    {
        internal const int DbfId = 54147;

        [LeagueCard("ULD_177", 54147, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { DeathrattleTask = new DrawTask(8) };
        }
    }
}

namespace SabberStoneCore.CardSets.Standard
{
	using System.Collections.Generic;
	using SabberStoneCore.Actions;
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

	public partial class UldumCardsGen
	{
		private static void Define_ULD_177(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [ULD_177] Octosari - COST:8 [ATK:8/HP:8]
			// - Race: beast, Set: uldum, Rarity: legendary
			// --------------------------------------------------------
			// Text: <b>Deathrattle:</b> Draw 8 cards.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - DEATHRATTLE = 1
			// --------------------------------------------------------
			cards.Add("ULD_177", new CardDef(new Power
			{
				// TODO [ULD_177] Octosari && Test: Octosari_ULD_177
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
