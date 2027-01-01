// DRG_302 的联赛单卡行为文件：[LeagueCard] 反射自动注册，挂钩点见 LeagueCardAttribute。
﻿using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Tasks;
using System.Collections.Generic;
using System;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 墓地符文（DRG_302，dbf 54873）：4 费的牧师暗影法术。卡表文本「使一个随从获得“亡语：召唤该随从的两个复制。”」
    /// 规则出处（Hearthstone Wiki 的 Grave Rune 页，2026-12-19 下载原页读过）：备注一节只有一条——「Grave Rune's applied
    /// Deathrattle effect summons new copies of the target minion, rather than a strict copy with current enchantments」；
    /// 补丁记录：2021-03-25（Patch 20.0.0.77662）起法术派系是暗影（定义标签里已有 1635=6）。
    /// 定义在引擎自带的卡牌文件里，数值和卡表一致，所以联赛没有它的行、没有指纹可钉：挂无版本 [LeagueCard] 自动注册。
    /// 给目标挂墓地符文（DRG_302e）的附魔：引擎的附魔亡语路（Enchantment 里 DeathrattleTask 非空就点亮目标
    /// HasDeathrattle，到墓地才发，被沉默随附魔一起拆掉）。亡语召唤的两个复制是「新的复制」——附魔和临伤不带
    /// （wiki 的备注），走引擎自己的 SummonCopyTask：死者已在墓地，从卡定义生成新随从入场，场上满了就不召唤。
    /// 目标要求随从（REQ_TARGET_TO_PLAY + REQ_MINION_TARGET）：定义里没有出牌需求，在自己的 Configure 里补上。
    /// </summary>
    internal static partial class GraveRune
    {
        internal const int DbfId = 54873;
        internal const int EnchantDbfId = 55938;    // DRG_302e

        [LeagueCard("DRG_302", 54873, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int>
            {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 },
                { PlayReq.REQ_MINION_TARGET, 0 }
            });
            card.Power = new Power { PowerTask = new AddEnchantmentTask("DRG_302e", EntityType.TARGET) };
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

	public partial class DragonsCardsGen
	{
		private static void Define_DRG_302(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- SPELL - PRIEST
			// [DRG_302] Grave Rune - COST:4
			// - Fac: neutral, Set: dragons, Rarity: common
			// --------------------------------------------------------
			// Text: Give a minion "<b>Deathrattle:</b> Summon 2 copies of this."
			// --------------------------------------------------------
			// RefTag:
			// - DEATHRATTLE = 1
			// --------------------------------------------------------
			cards.Add("DRG_302", new CardDef(new Power
			{
				// TODO [DRG_302] Grave Rune && Test: Grave Rune_DRG_302
				InfoCardId = "DRG_302e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
