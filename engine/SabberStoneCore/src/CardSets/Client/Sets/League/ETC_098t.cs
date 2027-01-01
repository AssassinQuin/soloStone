// ETC_098 的联赛单卡行为文件：[LeagueCard] 反射自动注册，挂钩点见 LeagueCardAttribute。
﻿using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enchants;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class WorgenRoadie
    {

        // 乐器箱（ETC_098t）：0/3，亡语把一张随机武器放进箱子对手的手牌（就是场务玩家的手牌）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 b049d529ecb8）。
        [LeagueCard("ETC_098t", 94860, Version = "b049d529ecb8")]
        internal static void ConfigureCase(Card card)
        {
            card.Implemented = true;
            card.Tags[GameTag.DEATHRATTLE] = 1;   // 卡表行自带（mechanics 里），这里点亮一次不依赖行
            card.Power = new Power { DeathrattleTask = new CustomTask((g, c, s, t, k) => {
                var recipient = c.Opponent;
                if (recipient == null) return;
                Card[] pool = WeaponPool;
                if (pool.Length == 0) return;
                Card pick = pool[g.Random.Next(pool.Length)];
                g.OnRandomHappened(true);
                var weapon = Entity.FromCard(recipient, pick,
                    new EntityData { { GameTag.DISPLAYED_CREATOR, s.Id } });
                HiddenZoneRules.SetProvenance(weapon, new Provenance(ProvenanceKind.RandomCard,
                    0, (int)CardType.WEAPON, (int)CardClass.INVALID));
                Generic.AddHandPhase(recipient, weapon);
            }) };
        }
    }
}
