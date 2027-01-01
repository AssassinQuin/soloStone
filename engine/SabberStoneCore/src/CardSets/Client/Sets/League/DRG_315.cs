// DRG_315 的联赛单卡行为文件：[LeagueCard] 反射自动注册，挂钩点见 LeagueCardAttribute。
﻿using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 森然巨化（DRG_315，dbf 55035）：0 费的德鲁伊自然法术。卡表文本「使你牌库中的所有随从牌获得+2/+2，且法力值消耗增加（1）点（最高不超过10点）。」
    /// 规则出处（Hearthstone Wiki 的 Embiggen 页，2026-12-15 下载原页读过）：卡面「Give all minions in your deck +2/+2.
    /// They cost (1) more (up to 10).」；页面没有 Notes 一节；卡面的最后一条改动只换了画师（Patch 16.2.0.39954，2020-01-21）。
    /// 定义在引擎自带的卡牌文件里，数值和卡表一致，所以联赛没有它的行、没有指纹可钉：挂无版本 [LeagueCard] 自动注册（ULD_208 同一条路）。
    /// 牌库里的每张随从牌各挂一次森然巨化（DRG_315e，「+2/+2。」的数值附魔）和 Costly Embiggening（DRG_315e2，「Costs (1) more.」的费用附魔），
    /// 和零售数据一样是两个附魔。「最高不超过 10」：挂费用附魔前先看那张牌此刻的费用，已经 ≥ 10 的不再挂——
    /// min(费用+1, 10) 对基础费用完全等价（10 费以上的 +1 本来就被封顶吞掉）；引擎的费用附魔走 CostRules.AddModifier，
    /// 只收 ADD/SUB/SET/MUL，带不了 CAP 算子。近似：≥10 费的牌之后被别的效果减费时，少这一次 +1。
    /// </summary>
    internal static partial class Embiggen
    {
        internal const int DbfId = 55035;
        internal const string StatsEnchantId = "DRG_315e";
        internal const string CostEnchantId = "DRG_315e2";

        [LeagueCard("DRG_315", 55035, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                foreach (IPlayable deckCard in controller.DeckZone.Where(p => p.Card.Type == CardType.MINION).ToArray())
                {
                    Generic.AddEnchantmentBlock(game, Cards.FromId(StatsEnchantId), (IPlayable)source, deckCard);
                    // 「最高不超过 10」：+1 在 10 处封顶，对 10 费以上的牌读不出来，直接不挂（见类注释）。
                    if (deckCard.Cost < 10)
                        Generic.AddEnchantmentBlock(game, Cards.FromId(CostEnchantId), (IPlayable)source, deckCard);
                }
            }) };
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
		private static void Define_DRG_315(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ SPELL - DRUID
			// [DRG_315] Embiggen - COST:0
			// - Set: dragons, Rarity: epic
			// --------------------------------------------------------
			// Text: Give all minions in your deck +2/+2. They cost (1) more <i>(up to 10)</i>.
			// --------------------------------------------------------
			cards.Add("DRG_315", new CardDef(new Power
			{
				// TODO [DRG_315] Embiggen && Test: Embiggen_DRG_315
				//PowerTask = ComplexTask.Create(
				//	new FlagTask(true, ComplexTask.Create(
				//		new IncludeTask(EntityType.DECK),
				//		new FilterStackTask(SelfCondition.IsMinion),
				//		new AddEnchantmentTask("DRG_315e", EntityType.STACK))))
			}));
		}
	}
}
