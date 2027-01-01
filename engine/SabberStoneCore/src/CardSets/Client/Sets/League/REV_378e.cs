// REV_378 的联赛单卡行为文件：[LeagueCard] 反射自动注册，挂钩点见 LeagueCardAttribute。
﻿using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Actions;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class ForensicDuster
    {

        // 税附魔 掸粉（REV_378e）：对手的随从牌加 1 费，对手自己的回合结束到期（法术不受影响）。
        // Restless（GIL_203 责难同一条路）：战吼之后才进对手手牌的随从牌同样要吃税——
        // OP_HAND 光环不 Restless 就只在挂上那一刻扫一遍，后进手牌的牌不受影响（PITFALLS 的 GIL_203）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 23b2967719e8）。
        [LeagueCard("REV_378e", 85056, Version = "69aeab757221")]
        internal static void ConfigureTax(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Aura = new Aura(AuraType.OP_HAND, Effects.AddCost(1)) {
                Condition = SelfCondition.IsMinion,
                RemoveTrigger = (TriggerType.TURN_END, SelfCondition.IsOpTurn),
                Restless = true } };
        }
    }
}
