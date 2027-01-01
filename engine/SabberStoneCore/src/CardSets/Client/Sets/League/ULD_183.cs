// ULD_183 的联赛单卡行为文件：[LeagueCard] 反射自动注册，挂钩点见 LeagueCardAttribute。
﻿using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 阿努比萨斯战争使者（ULD_183，dbf 54257）：9 费 9/6 的中立普通随从。卡表文本「亡语：使你手牌中的所有随从牌获得+3/+3。」
    /// 规则出处（Hearthstone Wiki 的 Anubisath Warbringer 页，2026-12-14 下载原页读过）：卡面「Deathrattle: Give all minions in
    /// your hand +3/+3.」；补丁记录里没有卡面改动；页面没有备注一节。
    /// 定义在引擎自带的卡牌文件里，数值和卡表一致，所以联赛没有它的行、没有指纹可钉：挂无版本 [LeagueCard] 自动注册。
    /// 手里的每张随从牌各挂一次阿努比萨斯之力（ULD_183e，+3/+3 的数值附魔）；手里没有随从就什么都不发生。
    /// </summary>
    internal static partial class AnubisathWarbringer
    {
        internal const int DbfId = 54257;

        [LeagueCard("ULD_183", 54257, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                DeathrattleTask = new CustomTask((game, controller, source, target, stack) => {
                    foreach (IPlayable handCard in controller.HandZone.Where(p => p is Minion).ToArray())
                        Generic.AddEnchantmentBlock(game, Cards.FromId("ULD_183e"), (IPlayable)source, handCard);
                })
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
		private static void Define_ULD_183(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [ULD_183] Anubisath Warbringer - COST:9 [ATK:9/HP:6]
			// - Set: uldum, Rarity: common
			// --------------------------------------------------------
			// Text: <b>Deathrattle:</b> Give all minions in your hand +3/+3.
			// --------------------------------------------------------
			// GameTag:
			// - DEATHRATTLE = 1
			// --------------------------------------------------------
			cards.Add("ULD_183", new CardDef(new Power
			{
				// TODO [ULD_183] Anubisath Warbringer && Test: Anubisath Warbringer_ULD_183
				InfoCardId = "ULD_183e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
