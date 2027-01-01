// ULD_258 的联赛单卡行为文件：[LeagueCard] 反射自动注册，挂钩点见 LeagueCardAttribute。
﻿using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Tasks;
using SabberStoneCore.Triggers;
using System.Linq;
using System;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 硕铠鼠（ULD_258，dbf 53800）：6 费 4/8 的战士野兽传说随从，嘲讽。卡表文本「在你的回合结束时，使你手牌中所有嘲讽随从牌获得+2/+2。」
    /// 规则出处（Hearthstone Wiki 的 Armagedillo 页，2026-12-19 下载原页读过）：页面没有备注一节；补丁记录里最后一条卡面改动是
    /// 「Patch 26.0.0.170824 (2023-04-04): Now has 8 health (Up from 7)」——8 血是现行值，定义标签里已是 8。
    /// 「Your turn」是自己的回合结束（触发器不设 EitherTurn，对面回合结束不发）； buff 是手牌上的永久数值附魔
    /// （坚不可摧 ULD_258e 的 +2/+2），打出后跟着实体走；回合结束时恰好在手里的嘲讽随从牌各加一次，之后抽到的不追溯。
    /// 定义在引擎自带的卡牌文件里，数值和卡表一致，所以联赛没有它的行、没有指纹可钉：挂无版本 [LeagueCard] 自动注册。
    /// </summary>
    internal static partial class Armagedillo
    {
        internal const int DbfId = 53800;
        internal const int EnchantDbfId = 53801;    // ULD_258e

        [LeagueCard("ULD_258", 53800, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.TURN_END) {
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        foreach (Minion handMinion in controller.HandZone
                            .Where(p => p is Minion m && m.HasTaunt).ToArray())
                            Generic.AddEnchantmentBlock(game, Cards.FromId("ULD_258e"), (IPlayable)source, handMinion);
                    })
                }
            };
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
		private static void Define_ULD_258(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - WARRIOR
			// [ULD_258] Armagedillo - COST:6 [ATK:4/HP:7]
			// - Race: beast, Set: uldum, Rarity: legendary
			// --------------------------------------------------------
			// Text: [x]<b>Taunt</b>
			//       At the end of your turn,
			//       give all <b>Taunt</b> minions
			//       in your hand +2/+2.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - TAUNT = 1
			// --------------------------------------------------------
			cards.Add("ULD_258", new CardDef(new Power
			{
				// TODO [ULD_258] Armagedillo && Test: Armagedillo_ULD_258
				InfoCardId = "ULD_258e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
