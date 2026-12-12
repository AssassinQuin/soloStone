using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Identity;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 阿曼苏尔（TTN_429，dbf 97103）：7 费 3/10 牧师传说泰坦。「泰坦。随从用了泰坦技能之后，从任意职业发现一张
    /// 传说随从。」泰坦本身（三个技能怎么用）在 Actions/TitanRules；「随从用了泰坦技能之后」的钩子也在那里
    /// （TitanRules.AfterAbility），这里只写他的三个技能牌各做什么。
    /// 规则出处（Hearthstone Wiki 的 Aman'Thul 页，2026-12-12 查）：卡面「After this uses an ability, Discover any
    /// Legendary minion from any class」（2025-02-18 起的现行文本）；全标签 CLASS=6 COST=7 ATK=3 HEALTH=10
    /// TITAN=1（定义行里没有 DISCOVER 标签，发现写在卡面上）；页面列的机制有 Copy、Discover、Remove from game、Summon。发现用引擎发现任务的
    /// Criteria 构造（CardType.MINION + RARITY=LEGENDARY，不限职业）——现成的 DiscoverType.LEGENDARY_MINIONS
    /// 的选项动作是「召唤」（那是寻宝宝藏王冠的效果），阿曼苏尔发现的进手牌，选项动作要 HAND；池子里有行为的
    /// 传说随从有几张算几张，池子的大小在 proof 里打印。
    /// 「扫出历史」给第二个目标开一个续接的选择（照造物协议 TTN_430 的 DecisionSpellTask + DiscoverThenContinueTask，
    /// 续接的选项照乐队经理 ETC_080 的样子从场上取）；「英雄视界」召唤后直接在实体上写嘲讽和生命偷取的标签
    /// （照 Griftah、Nebula 的写法——附魔不建实体的那类状态就写在实体标签上）。
    /// 「扫出历史」只有一个敌方随从时给不给用，页面上没有写；引擎照简报的读法：少于两个就不给用（目标的可用性谓词），
    /// 第 9 节记了。
    /// </summary>
    internal static class AmanThul
    {
        internal const string Stars = "TTN_429t";
        internal const string Strike = "TTN_429t2";
        internal const string Heroes = "TTN_429t3";
        // 众神之父的威能（TTN_429e，+2/+2）注册在幕后写生人（TitanographerOsk）的文件里——用它的卡牌，不在这里再登记。
        internal const string Power = "TTN_429e";

        [LeagueCard("TTN_429", 97103, Version = "13ea64b93c85")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            // 三个技能，照卡面顺序；技能怎么用、怎么代替攻击是 Actions/TitanRules 的事。
            card.TitanAbilities = new[] { Stars, Strike, Heroes };
            // 「随从用了泰坦技能之后，从任意职业发现一张传说随从」：挂在技能之后的触发上；发现照上面的读法
            // （Criteria 构造、发现的进手牌）。
            card.Power = new Power {
                Trigger = TitanRules.AfterAbility(new DiscoverTask(CardType.MINION, CardClass.INVALID,
                    (GameTag.RARITY, RelaSign.EQ, (int)Rarity.LEGENDARY), ChoiceAction.HAND))
            };
        }

        // 塑造星辰（TTN_429t，dbf 97105）：「选择一个非泰坦随从。召唤一个它的复制，并使其获得 +2/+2。」
        // 复制走引擎自己的 Generic.Copy（照幕后写生人的同款效果；泰坦不是合法目标：列技能的目标时就不列泰坦，
        // SourceTargetingPredicate 在 Controller.Options 里判，任务里再挡一道）；+2/+2 是上游的 TTN_429e 附魔。
        [LeagueCard("TTN_429t", 97105, Version = "aaf652633a32")]
        internal static void ConfigureStars(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                [PlayReq.REQ_TARGET_TO_PLAY] = 0, [PlayReq.REQ_MINION_TARGET] = 0, [PlayReq.REQ_TARGET_IF_AVAILABLE] = 0 });
                // 「非泰坦随从」：目标里不列泰坦（2772 是 TITAN 的标签号），阿曼苏尔自己也在其内。
                card.SourceTargetingPredicate = (source, target) => target is Minion m && m.Card[(GameTag)2772] == 0;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                if (!(t is Minion original) || original[(GameTag)2772] != 0   // 2772 是 TITAN 的标签号（枚举里没有名字）
                    || original.Zone != original.Controller.BoardZone || c.BoardZone.IsFull) return;
                Generic.Copy(c, s, original, Zone.PLAY, preserveBoardMinionState: true,
                    initialize: copy => Generic.AddEnchantmentBlock(g, Cards.FromId(Power), (IPlayable)s, copy));
            }) };
        }

        // 扫出历史（TTN_429t2，dbf 97106）：「选择两个敌方随从。将它们移出对局。」第一个照目标，第二个照续接的选择
        // （造物协议的 DecisionSpellTask + DiscoverThenContinueTask）；移出对局走引擎自己的 Generic.RemoveMinionFromGame
        // （吞食者穆坦努斯、送入虚空的那条路：不走死亡、不触发亡语）。对手少于两个随从时不给用（页面上没写只有
        // 一个时怎么办——简报的读法，第 9 节记了）；选完第一个之后场上凑不齐第二个就没有选择可开，续接什么都不做。
        // 选项是牌不是实体（选择机制的形状），同名随从只列一次，移走场上第一个同名——同名的随从除了这一局攒下的
        // 伤害和状态以外没有分别，这是我的读法。
        [LeagueCard("TTN_429t2", 97106, Version = "071ae283ddd9")]
        internal static void ConfigureStrike(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                [PlayReq.REQ_TARGET_TO_PLAY] = 0, [PlayReq.REQ_MINION_TARGET] = 0, [PlayReq.REQ_ENEMY_TARGET] = 0 });
            card.TargetingAvailabilityPredicate = (c, _) => c.Opponent.BoardZone.Interactable.Count() >= 2;
            card.Power = new Power { PowerTask = new DecisionSpellTask("league/ttn-429t2-strike-from-history/v1",
                new CustomTask((g, c, s, t, k) => {
                    if (t is Minion first && first.Zone == first.Controller.BoardZone) Generic.RemoveMinionFromGame(first);
                }),
                new DiscoverThenContinueTask((g, c, s, k) =>
                    c.Opponent.BoardZone.Interactable.Select(m => m.Card).Distinct(CardIdentity.Comparer).ToArray()),
                new CustomTask((g, c, s, t, k) => {
                    var chosen = k.Playables?.LastOrDefault();
                    if (chosen == null) return;
                    var minion = c.Opponent.BoardZone.FirstOrDefault(m => m.Card.Id == chosen.Card.Id);
                    if (minion != null) Generic.RemoveMinionFromGame(minion);
                })) };
        }

        // 英雄视界（TTN_429t3，dbf 97107）：「召唤一个随机的 6 费随从，并使其获得嘲讽和生命偷取。」
        // 随机 6 费照引擎自己的随机随从任务（RandomMinionTask(GameTag.COST, 6)：本局随机池，泰坦不进池，
        // 满场时 SummonTask 自己停——随机的那只就召不出来）；嘲讽和生命偷取写在召唤实体自己的标签上
        // （照 Griftah、Nebula 给随从写 TAUNT 的写法）。
        [LeagueCard("TTN_429t3", 97107, Version = "1f2a4800e44f")]
        internal static void ConfigureHeroes(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = ComplexTask.Create(
                new RandomMinionTask(GameTag.COST, 6),
                new CustomTask((g, c, s, t, k) => {
                    if (k?.Playables?.LastOrDefault() is Minion summoned)
                    {
                        summoned[GameTag.TAUNT] = 1;
                        summoned[GameTag.LIFESTEAL] = 1;
                    }
                }),
                new SummonTask()) };
        }
    }
}
