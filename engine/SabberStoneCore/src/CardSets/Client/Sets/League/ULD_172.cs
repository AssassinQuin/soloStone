// ULD_172 的联赛单卡行为文件：[LeagueCard] 反射自动注册，挂钩点见 LeagueCardAttribute。
﻿using System.Linq;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 鱼人之灾祸（ULD_172，dbf 53985）：3 费的萨满史诗法术（奥丹姆奇兵）。
    /// 卡表文本「随机将所有随从变形成为鱼人。」
    /// 规则出处（Hearthstone Wiki 的 Plague of Murlocs 页，2026-12-20 下载原页读过）：卡面「Transform all minions
    /// into random Murlocs.」；页面没有备注一节，改动记录只有 15.0 添加卡牌；页面的「Generated cards」列出的
    /// 生成池是「Summoned Murlocs」（召唤鱼人的那口池）。
    /// 「所有随从」= 两边的板都变；每个随从独立地从鱼人池（OfflinePoolFilter：随从、种族 = 鱼人；照铁锈特使
    /// 拉斯维克斯的莫古尔戈 Prime「随机召唤鱼人」的同一口池、同一写法，只取中立的鱼人）里随机挑一张变过去，
    /// 可以变出重复的卡；池空时这个随从不变。变形走引擎的 TransformTask（ctx.Transform）。
    /// 定义在引擎自带的卡牌文件里，数值和卡表一致，联赛没有它的行、没有指纹可钉：不挂 [LeagueCard]，
    /// 照 ULD_208 的做法挂 [LeagueCard] 自动注册。
    /// </summary>
    internal static class PlagueOfMurlocs
    {
        internal const int DbfId = 53985;

        private static readonly OfflinePoolFilter MurlocPool =
            OfflinePoolFilter.Random(type: CardType.MINION, race: Race.MURLOC);

        [LeagueCard("ULD_172", 53985, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask(Plague) };
        }

        [OfflinePool("ULD_172", DbfId)]
        internal static PoolRequirement[] DeclareMurlocPool() => new[] {
            new PoolRequirement("any-murloc", MurlocPool, new[] { "NEUTRAL" },
                destination: PoolDestination.Transform)
        };

        private static void Plague(SabberStoneCore.Model.Game game, Controller controller, IEntity source,
            IPlayable target, TaskStack stack)
        {
            // 先拍快照：前面的变形不改后面的选择对象。
            var board = controller.BoardZone.ToArray()
                .Concat(controller.Opponent.BoardZone.ToArray())
                .Where(m => !m.ToBeDestroyed)
                .ToArray();
            var ctx = new EffectContext(game, controller.Id, source.Id, target?.Id, stack);
            foreach (var minion in board)
            {
                Card pick = ctx.PickRandomCard(MurlocPool, recipeDbfId: DbfId);
                if (pick == null) continue;
                game.OnRandomHappened(board.Length > 1);
                ctx.Transform(minion.Id, pick.Id);
            }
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
		private static void Define_ULD_172(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- SPELL - SHAMAN
			// [ULD_172] Plague of Murlocs - COST:3
			// - Set: uldum, Rarity: epic
			// --------------------------------------------------------
			// Text: Transform all minions into random Murlocs.
			// --------------------------------------------------------
			cards.Add("ULD_172", new CardDef(new Power
			{
				// TODO [ULD_172] Plague of Murlocs && Test: Plague of Murlocs_ULD_172
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
