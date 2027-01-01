// ULD_706 的联赛单卡行为文件：[LeagueCard] 反射自动注册，挂钩点见 LeagueCardAttribute。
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
    /// 显眼的诱饵（ULD_706，dbf 54296）：6 费 5/5 的中立史诗随从。卡表文本「亡语：每个玩家从手牌中召唤法力值消耗最低的随从。」
    /// 规则出处（Hearthstone Wiki 的 Blatant Decoy 页，读原页）：卡面「Deathrattle: Each player summons the
    /// lowest Cost minion from their hand.」；页面没有备注一节。
    /// 双方各从自己手里挑法力值消耗最低的随从（原实体离场召唤；几只并列最低时随机一只——页面上没有备注，按「随机一只」的
    /// 最直接读法）；手里没有随从的那家什么都不发生；场满不召唤。定义在引擎自带的卡牌文件里、数值和卡表一致，
    /// 联赛没有它的行：挂无版本 [LeagueCard] 自动注册。
    /// </summary>
    internal static class BlatantDecoy
    {
        internal const int DbfId = 54296;

        [LeagueCard("ULD_706", 54296, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                DeathrattleTask = new CustomTask((game, controller, source, target, stack) => {
                    SummonLowest(game, controller, source);
                    SummonLowest(game, controller.Opponent, source);
                })
            };
        }

        private static void SummonLowest(Game game, Controller player, IEntity source)
        {
            if (player == null || player.BoardZone.IsFull) return;
            var minions = player.HandZone.OfType<Minion>().ToArray();
            if (minions.Length == 0) return;
            // 「法力值消耗最低」读实付费（m.Cost，含减费附魔与光环），不读卡面费：实机 game-2026_12_20_10_32_41-60
            // 第 137 步，手牌里被减到 0 费的恩佐斯（卡面 15）是全场最低，记录召唤它；按卡面费会选卡面 2 费的假面狂欢者。
            int lowest = minions.Min(m => m.Cost);
            var ties = minions.Where(m => m.Cost == lowest).ToArray();
            Minion chosen = ties.Length == 1 ? ties[0] : ties[game.Random.Next(ties.Length)];
            if (ties.Length > 1) game.OnRandomHappened(true);
            Generic.RemoveFromZone(player, chosen);
            Generic.SummonBlock(game, chosen, -1, source);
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
		private static void Define_ULD_706(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [ULD_706] Blatant Decoy - COST:6 [ATK:5/HP:5]
			// - Set: uldum, Rarity: epic
			// --------------------------------------------------------
			// Text: [x]<b>Deathrattle:</b> Each player
			//       summons the lowest Cost
			//       minion from their hand.
			// --------------------------------------------------------
			// GameTag:
			// - DEATHRATTLE = 1
			// --------------------------------------------------------
			cards.Add("ULD_706", new CardDef(new Power
			{
				// TODO [ULD_706] Blatant Decoy && Test: Blatant Decoy_ULD_706
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
