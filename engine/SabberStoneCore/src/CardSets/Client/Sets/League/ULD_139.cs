// ULD_139 的联赛单卡行为文件：[LeagueCard] 反射自动注册，挂钩点见 LeagueCardAttribute。
﻿using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 启迪者伊莉斯（ULD_139，dbf 53620）：5 费 5/5 的德鲁伊传说随从。卡表文本「战吼：如果你的牌库里没有相同的牌，则复制你的手牌。」
    /// 规则出处（Hearthstone Wiki 的 Elise the Enlightened 页，2026-12-15 下载原页读过）：卡面「Battlecry: If your deck has no
    /// duplicates, duplicate your hand.」；卡面的最后一条改动是「Patch 15.2.0.33717 (2019-09-10): Elise the Enlightened now
    /// generates duplicate copies from left to right.」——复制品按手牌从左到右进来，不是随机；页面没有 Notes 一节。
    /// 「如果你的牌库里没有相同的牌」看打出去那一刻的牌库：Highlander 页的 Notes（同日下载读过）「Highlander Battlecries
    /// check for your current deck state when played.」，引擎对这句话的现成读法是 SelfCondition.IsNoDupeInDeck
    /// （雷诺 CORE_LOE_011 同一读法）。
    /// 定义在引擎自带的卡牌文件里，数值和卡表一致，所以联赛没有它的行、没有指纹可钉：挂无版本 [LeagueCard] 自动注册
    /// （ULD_208 同一条路）。手里的每张牌按从左到右各复制一张置入手牌（补丁 15.2.0 的读法）；满手时多出来的烧掉
    /// （Generic.AddHandPhase 自带）。
    /// </summary>
    internal static class EliseTheEnlightened
    {
        internal const int DbfId = 53620;

        [LeagueCard("ULD_139", 53620, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = ComplexTask.Create(
                new ConditionTask(EntityType.SOURCE, SelfCondition.IsNoDupeInDeck),
                new FlagTask(true, new CustomTask((game, controller, source, target, stack) => {
                    foreach (IPlayable handCard in controller.HandZone.ToArray())
                        Generic.AddHandPhase(controller, Entity.FromCard(controller, handCard.Card,
                            new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id }));
                }))) };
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
		private static void Define_ULD_139(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- MINION - DRUID
			// [ULD_139] Elise the Enlightened - COST:5 [ATK:5/HP:5]
			// - Set: uldum, Rarity: legendary
			// --------------------------------------------------------
			// Text: <b>Battlecry:</b> If your deck has no duplicates, duplicate your hand.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("ULD_139", new CardDef(new Power
			{
				// TODO [ULD_139] Elise the Enlightened && Test: Elise the Enlightened_ULD_139
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
