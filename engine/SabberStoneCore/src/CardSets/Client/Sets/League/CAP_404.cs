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
    /// 强力裁决（CAP_404，dbf 127058）：2 费法术，卡表文本「下个回合，敌方随从牌的法力值消耗增加（2）点。
    /// 将两张3/3的卧底小鬼置入敌方牌库。」附魔破坏气氛（CAP_404e，dbf 127059）：对手手牌的随从牌 +2 费。
    /// 规则出处（实战重演，2026-12-18 库 game-2026_12_14_22_03_28-04 第 40 步；Hearthstone Wiki 的 Harsh
    /// Sentence 页，诊断代理下载原页读过）：税在打出的当刻就挂上（记录里施法者的回合内对手手牌已是加税后的
    /// 费用），到对手回合结束撤——原来的登记把 +2 挂在对手回合开始的触发上，记录的窗口对不上。两张卡的定义
    /// 都在自带的卡牌文件里、和卡表一致，联赛没有带指纹的行，挂不了 [LeagueCard]。池目录把这张卡钉成
    /// standard-module（StandardSets.Record 在 ESCAPEFROM_VIOLET_HOLD 模块里做），所以 register 行留在
    /// ESCAPEFROM_VIOLET_HOLD/EscapeFromVioletHoldCards.cs，行为指向本文件（旧的登记在 HarshSentence.cs，已删）。
    /// </summary>
    internal static class HarshSentence
    {
        internal const int DbfId = 127058;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                new AddCardTo("CAP_400t2t", EntityType.OP_DECK, 2).Process(g, c, s, t, stack);
                // 税随施法挂上（不再等对手回合开始的触发）；撤的时机在附魔自己的 RemoveTrigger 里。
                new AddEnchantmentTask("CAP_404e", EntityType.CONTROLLER).Process(g, c, s, t, stack);
            }) };
        }

        internal static void ConfigureTax(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Aura = new Aura(AuraType.OP_HAND, Effects.AddCost(2)) {
                Condition = SelfCondition.IsMinion,
                RemoveTrigger = (TriggerType.TURN_END, SelfCondition.IsOpTurn)
            } };
        }
    }
}
