// DRG_037 的联赛单卡行为文件：[LeagueCard] 反射自动注册，挂钩点见 LeagueCardAttribute。
﻿using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Tasks;
using System.Collections.Generic;
using System.Linq;
using System;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 菲里克·飞刺（DRG_037，dbf 55105）：6 费 4/4 的潜行者传说随从。卡表文本「战吼：消灭一个随从及其所有的复制（无论它们在哪）。」
    /// 规则出处（Hearthstone Wiki 的 Flik Skyshiv 页，2026-12-19 下载原页读过）：
    /// <list type="bullet">
    /// <item>「Flik destroys the target and all copies on the board plus in both players' hand and deck, but does not
    /// affect the graveyard」——被点名的随从和它的复制在双方的战场、手牌、牌库里都消灭；墓地不动。</item>
    /// <item>「Matching by name, not card ID」「Same-named cards from different sets count」「Tokens like Jade Golems
    /// and Treants are treated the same way」「Same-named cards of other types are also destroyed」——按名字认复制，
    /// 不按卡牌 ID：不同印刷、代币、别的牌种（同名法术等）一起消灭。</item>
    /// <item>「Transformed minions」——变形过的也算（弗洛普变成的玛里苟斯在手里也死）：变形后的实体身上就是新名字。</item>
    /// <item>「Dormant minions are not destroyed」——休眠的随从不消灭。本文件照写这个跳过；休眠局面的断言没有摆
    /// （休眠要走一整轮回合），按近似在 proof 头里声明（Tar Slick 的先例）。</item>
    /// </list>
    /// 定义在引擎自带的卡牌文件里，数值和卡表一致，所以联赛没有它的行、没有指纹可钉：挂无版本 [LeagueCard] 自动注册。
    /// 消灭走两条引擎路：战场上的复制记死亡上下文后标 ToBeDestroyed（DestroyTask 同款，死亡阶段统一结算，
    /// 复制的亡语照发）；手牌和牌库里的复制走 Generic.DestroyCardBlock（离场进墓地，'被销毁'的触发照发）。
    /// 复制按 Card.Name 认：卡表名字（标签 185），变形卡（沃特芬改名的、变形药的）身上是新名字，照名单认正是零售规则。
    /// 目标要求随从（REQ_TARGET_TO_PLAY + REQ_MINION_TARGET）：定义里没有出牌需求，在自己的 Configure 里补上。
    /// </summary>
    internal static class FlikSkyshiv
    {
        internal const int DbfId = 55105;

        [LeagueCard("DRG_037", 55105, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int>
            {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 },
                { PlayReq.REQ_MINION_TARGET, 0 }
            });
            card.Power = new Power { PowerTask = ComplexTask.Create(
                new CustomTask(DestroyCopies),
                new DestroyTask(EntityType.TARGET)) };
        }

        // 战吼先消灭复制（双方的手牌、牌库、战场上除目标以外的），目标自己交给 DestroyTask 带完整死亡上下文地消灭。
        // 只遍历手牌、牌库、战场：墓地和暂离区（未触发的法术反制牌这类）按页面备注不动。
        private static readonly Action<Game, Controller, IEntity, IPlayable, TaskStack> DestroyCopies
            = delegate (Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            string name = target.Card.Name;
            foreach (Controller player in new[] { game.Player1, game.Player2 })
            {
                foreach (IPlayable hidden in player.HandZone.ToArray()
                    .Concat<IPlayable>(player.DeckZone.ToArray()))
                    if (hidden.Card.Name == name)
                        Generic.DestroyCardBlock(player, hidden);
                foreach (Minion board in player.BoardZone
                    .Where(m => m != target && !m.IsDormant && m.Card.Name == name).ToArray())
                {
                    DeathContextRules.RecordDestroy(board, source);
                    board.Destroy();
                }
            }
        };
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
		private static void Define_DRG_037(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- MINION - ROGUE
			// [DRG_037] Flik Skyshiv - COST:6 [ATK:4/HP:4]
			// - Set: dragons, Rarity: legendary
			// --------------------------------------------------------
			// Text: [x]<b>Battlecry:</b> Destroy a
			//       minion and all copies of it
			//       <i>(wherever they are)</i>.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("DRG_037", new CardDef(new Power
			{
				// TODO [DRG_037] Flik Skyshiv && Test: Flik Skyshiv_DRG_037
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
