using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 变异生命体（GDB_321，dbf 111982）：5 费 3/8 的中立史诗随从，全种族（Amalgam），卡表文本
    /// 「在本随从受到伤害并存活下来后，获得一项随机额外效果。」
    /// 规则出处：本页（Hearthstone Wiki 的 Mutating Lifeform 页，2026-12-15 下载原页读过）指向的
    /// Bonus Effect 页（同日下载原页读过）：额外效果是 8 项里随机一项——嘲讽、风怒、圣盾、剧毒、
    /// 隐身克星（Elusive，不能被法术或英雄技能指定为目标）、突袭、吸血、复生；Notes 里核到的限制
    /// （30.2 补丁）：突袭在「当回合已能正常攻击、本回合已经攻击过、或是对手的回合」时不给。
    /// 「已有的效果不再获得」这条出自披露时的 Hearthpwn 文（页面的 Notes 没有这一条；实现按不重复读——
    /// 重复获得一项已有关键字的随机结果只浪费触发，且页面的 wiki 标签也只列这 8 项），落笔时如实注明。
    /// 33.2 的修复（吸血按挨打那一下之前的顺序结算）由事件时序自然满足：效果在受伤事件里加，
    /// 只影响之后的伤害。存活 = 受伤后生命 > 0；八项的授予走 ApplyEffectTask（血嗣领袖莉亚德琳
    /// RLK_924 的关键字授予同一条路），随机取用 game.Random 并记 OnRandomHappened 一笔。
    /// </summary>
    internal static class MutatingLifeform
    {
        internal const int DbfId = 111982;

        // 池子按 Bonus Effect 页的顺序；OwnedTags 与它对齐，用来查「已有」和突袭的特判。
        private static readonly ApplyEffectTask[] Options = {
            new ApplyEffectTask(EntityType.SOURCE, new Effect(GameTag.TAUNT, EffectOperator.SET, 1)),
            new ApplyEffectTask(EntityType.SOURCE, new Effect(GameTag.WINDFURY, EffectOperator.SET, 1)),
            new ApplyEffectTask(EntityType.SOURCE, new Effect(GameTag.DIVINE_SHIELD, EffectOperator.SET, 1)),
            new ApplyEffectTask(EntityType.SOURCE, new Effect(GameTag.POISONOUS, EffectOperator.SET, 1)),
            new ApplyEffectTask(EntityType.SOURCE, new Effect(GameTag.CANT_BE_TARGETED_BY_SPELLS, EffectOperator.SET, 1),
                new Effect(GameTag.CANT_BE_TARGETED_BY_HERO_POWERS, EffectOperator.SET, 1)),
            new ApplyEffectTask(EntityType.SOURCE, Effects.Rush),
            new ApplyEffectTask(EntityType.SOURCE, new Effect(GameTag.LIFESTEAL, EffectOperator.SET, 1)),
            new ApplyEffectTask(EntityType.SOURCE, new Effect(GameTag.REBORN, EffectOperator.SET, 1)),
        };

        private static readonly GameTag[] OwnedTags = {
            GameTag.TAUNT, GameTag.WINDFURY, GameTag.DIVINE_SHIELD, GameTag.POISONOUS,
            GameTag.CANT_BE_TARGETED_BY_SPELLS, GameTag.RUSH, GameTag.LIFESTEAL, GameTag.REBORN,
        };

        [LeagueCard("GDB_321", DbfId, Version = "9e22ff329c08")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Trigger = new SabberStoneCore.Triggers.Trigger(SabberStoneCore.Enums.TriggerType.TAKE_DAMAGE) {
                TriggerSource = SabberStoneCore.Enums.TriggerSource.SELF,
                Condition = new SabberStoneCore.Conditions.SelfCondition(p => p is Minion),
                SingleTask = Gain
            } };
        }

        private static readonly ISimpleTask Gain = new CustomTask((game, controller, source, target, stack) => {
            if (source is not Minion me || me.Health <= 0) return;   // 没有存活下来
            var candidates = new List<int>();
            for (int i = 0; i < Options.Length; i++)
            {
                if (me[OwnedTags[i]] > 0) continue;                  // 已有的不再获得
                // 突袭的 Notes 限制：对手的回合、本回合攻击过、或当回合已能正常攻击时不给。
                if (OwnedTags[i] == GameTag.RUSH && (game.CurrentPlayer != me.Controller
                    || me.NumAttacksThisTurn > 0 || !me.IsExhausted))
                    continue;
                candidates.Add(i);
            }
            if (candidates.Count == 0) return;
            int pick = candidates[game.Random.Next(candidates.Count)];
            game.OnRandomHappened(true);
            Options[pick].Process(game, controller, source, null, stack);
        });
    }
}
