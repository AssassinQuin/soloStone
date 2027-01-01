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
    internal static partial class GolgannethTheThunderer
    {
        internal const string Oceans = "TTN_800t";
        internal const string Skies = "TTN_800t2";
        internal const string Wrath = "TTN_800t3";

        [LeagueCard("TTN_800", 96909, Version = "1bc7d2bc877d")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 三个技能，照卡面顺序；技能怎么用、怎么代替攻击是 Actions/TitanRules 的事。
            card.TitanAbilities = new[] { Oceans, Skies, Wrath };
            // 「你每个回合的第一张法术牌的法力值消耗减少（3）点」：真爱永恒同款的切换光环（打到手上和手里新抽的都算，
            // Condition = IsSpell 只说法术）。
            card.Power = new Power {
                Aura = new SwitchingAura(AuraType.HAND, SelfCondition.SpellsPlayedThisTurn(0), TriggerType.CAST_SPELL,
                        Effects.ReduceCost(3)) { Condition = SelfCondition.IsSpell }
            };
        }
    }
}
