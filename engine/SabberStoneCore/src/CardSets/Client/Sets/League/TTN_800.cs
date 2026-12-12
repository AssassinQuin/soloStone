using System;
using System.Collections.Generic;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 雷霆之神高戈奈斯（TTN_800，dbf 96909）：6 费 5/7 萨满传说泰坦。「泰坦。你每个回合的第一张法术牌的法力值消耗
    /// 减少（3）点。」泰坦本身（三个技能怎么用）在 Actions/TitanRules，这里只写他自己的话：减费光环和三个技能牌。
    /// 规则出处（Hearthstone Wiki 的 Golganneth, the Thunderer 页，2026-12-12 查）：卡面「Titan. Your first spell each
    /// turn costs (3) less.」；全标签 CLASS=8 COST=6 ATK=5 HEALTH=7 AURA=1 TITAN=1（光环关键字在卡面上）。
    /// 减费是引擎已有的那把工具（真爱永恒 LoveEverlasting 的 SwitchingAura：这个回合还没打过法术时开着，
    /// 施放一个法术就关掉，下个回合开始再开）。造成伤害的技能是随从的动作：不受法术伤害加成（DamageTask 默认
    /// 不加）、受这个泰坦的生命偷取和剧毒影响（引擎的伤害路径读来源随从的标签）、用了造成伤害的技能揭掉潜行
    /// （这三条都在 Actions/TitanRules.Use 里，proof 里对高戈奈斯各钉一条）。
    /// 「狂海怒涛」的全场伤害照麦芽岩浆（MaltedMagma）的 DamageTask(3, ENEMIES)，全体治疗照 HealTask(6, FRIENDS)
    /// （FRIENDS 是友方随从加英雄）；「天空之王」的「另一个随从」不列高戈奈斯自己（SourceTargetingPredicate，
    /// 列技能的目标时判）；「沙加恩之怒」照投资良机（InvestmentOpportunity）的 LeagueDraw：抽牌库里过载牌的第一张。
    /// </summary>
    internal static class GolgannethTheThunderer
    {
        internal const string Oceans = "TTN_800t";
        internal const string Skies = "TTN_800t2";
        internal const string Wrath = "TTN_800t3";

        [LeagueCard("TTN_800", 96909, Version = "55cc093c086b")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            // 三个技能，照卡面顺序；技能怎么用、怎么代替攻击是 Actions/TitanRules 的事。
            card.TitanAbilities = new[] { Oceans, Skies, Wrath };
            // 「你每个回合的第一张法术牌的法力值消耗减少（3）点」：真爱永恒同款的切换光环（打到手上和手里新抽的都算，
            // Condition = IsSpell 只说法术）。
            card.Power = new Power {
                Aura = new SwitchingAura(AuraType.HAND, SelfCondition.SpellsPlayedThisTurn(0), TriggerType.CAST_SPELL,
                        Effects.ReduceCost(3)) { Condition = SelfCondition.IsSpell }
            };
        }

        // 狂海怒涛（TTN_800t，dbf 96911）：「对所有敌人造成 3 点伤害，并使所有友方角色恢复 6 点生命值。」
        // 以高戈奈斯自己为伤害来源（麦芽岩浆的写法）：不受法术伤害加成，受他自己的生命偷取、剧毒影响，
        // 用了就揭潜行（三条都在 TitanRules.Use / Character.TakeDamage 里按随从来源结算）。
        [LeagueCard("TTN_800t", 96911, Version = "524f53c72299")]
        internal static void ConfigureOceans(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = ComplexTask.Create(
                new DamageTask(3, EntityType.ENEMIES),
                new HealTask(6, EntityType.FRIENDS)) };
        }

        // 天空之王（TTN_800t2，dbf 96912）：「对另一个随从造成 20 点伤害。」高戈奈斯自己不是合法目标：列技能的目标时
        // 按 SourceTargetingPredicate 不列自己（REQ_NONSELF_TARGET 对技能牌只是「要有目标」，不排除自己），任务里再挡一道。
        [LeagueCard("TTN_800t2", 96912, Version = "e0b7e4aec37f")]
        internal static void ConfigureSkies(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                [PlayReq.REQ_TARGET_TO_PLAY] = 0, [PlayReq.REQ_MINION_TARGET] = 0, [PlayReq.REQ_NONSELF_TARGET] = 0 });
                card.SourceTargetingPredicate = (source, target) => !ReferenceEquals(source, target);
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                if (ReferenceEquals(t, s)) return;
                new DamageTask(20, EntityType.TARGET).Process(g, c, s, t, k);
            }) };
        }

        // 沙加恩之怒（TTN_800t3，dbf 96913）：「抽三张过载牌。」照投资良机的 LeagueDraw.First：抽牌库里符合条件的
        // 第一张（没有符合条件的就停；抽满被烧掉的 LeagueDraw 自己挡）。
        // 近似：抽的是牌库顺序里最先的三张过载牌，不是从牌库的过载牌里随机挑三张（游戏里是否随机没有查到出处）。
        [LeagueCard("TTN_800t3", 96913, Version = "9fb8167aca4d")]
        internal static void ConfigureWrath(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                for (int i = 0; i < 3; i++)
                    if (LeagueDraw.First(c, p => p.Card[GameTag.OVERLOAD] > 0) == null) break;
            }) };
        }
    }
}
