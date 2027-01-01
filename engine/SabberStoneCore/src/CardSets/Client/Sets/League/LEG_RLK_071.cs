// 死亡骑士多卡聚合文件（拆单卡走 LegacyConvert --rename-single 批次）；[LeagueCard] 反射自动注册。
﻿using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class Patchwerk
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 75ba9c7b5138）。
        [LeagueCard("LEG_RLK_071", 113199, Version = "75ba9c7b5138")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                var creator = (IPlayable)source;
                var opponent = controller.Opponent;
                var board = opponent.BoardZone.Interactable;
                if (board.Length > 0)
                    board[game.Random.Next(board.Length)].Destroy();
                var hand = opponent.HandZone.Where(p => p is Minion).ToArray();
                if (hand.Length > 0)
                    Generic.DestroyCardBlock(opponent, hand[game.Random.Next(hand.Length)]);
                var deck = opponent.DeckZone.Where(p => p is Minion).ToArray();
                if (deck.Length > 0)
                    Generic.DestroyCardBlock(opponent, deck[game.Random.Next(deck.Length)]);
            }) };
        }
    }
}
