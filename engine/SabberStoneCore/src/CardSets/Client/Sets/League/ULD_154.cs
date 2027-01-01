// ULD_154 的联赛单卡行为文件：[LeagueCard] 反射自动注册，挂钩点见 LeagueCardAttribute。
﻿using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Tasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 土狼头领（ULD_154，dbf 53922）：4 费 3/3 的猎人野兽普通随从。卡表文本「战吼：如果你控制一个奥秘，便召唤两只2/2的土狼。」
    /// 规则出处（Hearthstone Wiki 的 Hyena Alpha 页，2026-12-19 下载原页读过）：页面没有备注一节，卡面文本本身就是全部规则——
    /// 「If you control a Secret」在战吼结算时判（手里有奥秘不算），奥秘在打出土狼头领的瞬间就得到满足。
    /// 定义在引擎自带的卡牌文件里，数值和卡表一致，所以联赛没有它的行、没有指纹可钉：挂无版本 [LeagueCard] 自动注册。
    /// 条件是引擎的 IsControllingSecret（自己这边的秘密区有一张），满足就召唤两只 2/2 的土狼（ULD_154t，白板代币）。
    /// </summary>
    internal static class HyenaAlpha
    {
        internal const int DbfId = 53922;
      // ULD_154t

        [LeagueCard("ULD_154", 53922, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = ComplexTask.Conditional(
                SelfCondition.IsControllingSecret,
                ComplexTask.Create(
                    new SummonTask("ULD_154t"),
                    new SummonTask("ULD_154t"))) };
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
		private static void Define_ULD_154(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- MINION - HUNTER
			// [ULD_154] Hyena Alpha - COST:4 [ATK:3/HP:3]
			// - Race: beast, Set: uldum, Rarity: rare
			// --------------------------------------------------------
			// Text: [x]<b>Battlecry:</b> If you control
			//       a <b>Secret</b>, summon two
			//       2/2 Hyenas.
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// --------------------------------------------------------
			// RefTag:
			// - SECRET = 1
			// --------------------------------------------------------
			cards.Add("ULD_154", new CardDef(new Power
			{
				// TODO [ULD_154] Hyena Alpha && Test: Hyena Alpha_ULD_154
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
