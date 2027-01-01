// ULD_327 的联赛单卡行为文件：[LeagueCard] 反射自动注册，挂钩点见 LeagueCardAttribute。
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
    /// 集市恶痞（ULD_327，dbf 54314）：5 费 3/5 的盗贼普通随从，突袭。卡表文本「战吼：随机将一张另一职业的随从牌置入你的手牌。」
    /// 规则出处（Hearthstone Wiki 的 Bazaar Mugger 页，2026-12-15 下载原页读过）：卡面「Rush Battlecry: Add a random minion
    /// from another class to your hand.」；补丁记录里卡面没有改动（最后一条是 Patch 15.0.0.32708 的加入记录）；页面没有 Notes。
    /// 突袭在定义标签里（RUSH），进场当回合的可攻击由引擎自己处理。另一职业 = 不是本方职业也不是中立的随从牌：
    /// 离线池的 OtherClass 模式就是这个判定（Matches 排除 NEUTRAL），类型再收窄到 MINION；离线池只收可收集且已实现的卡。
    /// 随机取牌走 game.Random + OnRandomHappened（AnimaExtractor 的 Extract 同一模板）。
    /// 定义在引擎自带的卡牌文件里，数值和卡表一致，所以联赛没有它的行、没有指纹可钉：挂无版本 [LeagueCard] 自动注册
    /// （ULD_208 同一条路）。
    /// </summary>
    internal static class BazaarMugger
    {
        internal const int DbfId = 54314;

        [LeagueCard("ULD_327", 54314, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                Card[] candidates = OfflineCardPools.Candidates(game, controller.HeroClass,
                    new OfflinePoolFilter(classMode: PoolClassMode.OtherClass, type: CardType.MINION),
                    source.Card.AssetId).ToArray();
                if (candidates.Length == 0) return;
                Card pick = candidates[game.Random.Next(candidates.Length)];
                game.OnRandomHappened(true);
                Generic.AddHandPhase(controller, Entity.FromCard(controller, pick,
                    new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id }));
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

	public partial class UldumCardsGen
	{
		private static void Define_ULD_327(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- MINION - ROGUE
			// [ULD_327] Bazaar Mugger - COST:5 [ATK:3/HP:5]
			// - Set: uldum, Rarity: rare
			// --------------------------------------------------------
			// Text: <b>Rush</b>
			//       <b>Battlecry:</b> Add a random minion from another class to your hand.
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// - RUSH = 1
			// --------------------------------------------------------
			cards.Add("ULD_327", new CardDef(new Power
			{
				// TODO [ULD_327] Bazaar Mugger && Test: Bazaar Mugger_ULD_327
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
