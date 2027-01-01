using System.Collections.Generic;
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
    /// 追踪术（DS1_184，dbf 1047）：狂野卡表这一版的文本是「发现一张你牌库中的牌」，自带的旧定义
    /// （CardDefs 那份）还是旧文本（「看三张、抽一张、弃其余」的上游行为）。本文件就是这张卡唯一的行为
    /// （2026-12-21 双版本退役）：还是牌顶三张挪进备选区、选中的一张进手牌，但选择按发现记
    /// （HistoryDiscoverId），答完由引擎的发现收口（DiscoverRealRules.Completed）发「在你发现一张牌后」——
    /// 卡面说「发现」就是发现（Hearthstone Wiki 的 Discover 页 Notes，2026-12-13 读过原页：玩家必须从给的牌里
    /// 选一张；游侠斥候页 Notes：卡面写「Discover」的都算）。
    /// </summary>
    internal static class CorrectedTracking
    {
        [LeagueCard("DS1_184", 1047, Version = "0cbca14061aa", UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Power = new Power { PowerTask = new CustomTask(OpenChoice) };
        }

        // 上游行为的原样（牌顶三张进备选区、开选择），加上按发现记：MarkDiscover 由这里的开选择点做，
        // league-discover-event 的扫描在 OfferPreparations 表里对不上这一路，卡的 proof（card-DS1_184）钉事件。
        private static void OpenChoice(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var deck = controller.DeckZone;
            if (deck.IsEmpty) return;
            var ids = new List<int>(3);
            for (int i = 0; i < 3 && deck.Count != 0; i++)
            {
                IPlayable entity = deck.Remove(deck.TopCard);
                ids.Add(entity.Id);
                controller.SetasideZone.Add(entity);
            }
            using (game.Facts.ChoiceOffers())
                Generic.CreateChoice(controller, source, ChoiceType.GENERAL, ChoiceAction.HAND, ids);
            // 卡面说「发现」：这次选择按发现记，答完发「在你发现一张牌后」。
            if (controller.Choice != null) game.Facts.MarkDiscover(controller.Choice);
        }
    }
}

namespace SabberStoneCore.CardSets.Standard
{
	#region copyright
	// SabberStone, Hearthstone Simulator in C# .NET Core
	// Copyright (C) 2017-2019 SabberStone Team, darkfriend77 & rnilva
	//
	// SabberStone is free software: you can redistribute it and/or modify
	// it under the terms of the GNU Affero General Public License as
	// published by the Free Software Foundation, either version 3 of the
	// License.
	// SabberStone is distributed in the hope that it will be useful,
	// but WITHOUT ANY WARRANTY; without even the implied warranty of
	// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
	// GNU Affero General Public License for more details.
	#endregion
	using System.Collections.Generic;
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
	using static SabberStoneCore.Enchants.Enchants;
	using SabberStoneCore.src.Loader;
	using System.Collections;
	// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

	public partial class CoreCardsGen
	{
		private static void Define_DS1_184(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- SPELL - HUNTER
			// [DS1_184] Tracking - COST:1
			// - Fac: neutral, Set: core, Rarity: free
			// --------------------------------------------------------
			// Text: Look at the top 3 cards of your deck. Draw one and discard the_others.
			// --------------------------------------------------------
			cards.Add("DS1_184", new CardDef(new Power
			{
				PowerTask = ComplexTask.Create(
					new FuncNumberTask(p =>
					{
						DeckZone deck = p.Controller.DeckZone;
						if (deck.IsEmpty) return 0;
						List<int> ids = new List<int>(3);
						for (int i = 0; i < 3 && deck.Count != 0; i++)
						{
							IPlayable entity = deck.Remove(deck.TopCard);
							ids.Add(entity.Id);
							p.Controller.SetasideZone.Add(entity);
						}

						Actions.Generic.CreateChoice(p.Controller, p,
							ChoiceType.GENERAL, ChoiceAction.HAND, ids);
						return 0;
					}))
			}));
		}
	}
}
