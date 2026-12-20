using SabberStoneCore.Enchants;
using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 嫉妒收割者（REV_011）：「在你使用一张对手的卡牌的复制后，偷取本体。」
    /// 「对手的卡牌的复制」看引擎的复制标记（PayloadRules.CopiedFromOpponent，复制发生时按来源的所属者记录，
    /// 牌表里有这张卡才打开标记，见 PayloadRules.CaptureTracking）。「本体」是对手手牌或牌库里
    /// 同一张牌（按卡牌身份 Card.Identity 认）的原实体，先找手牌、再找牌库，取找到的第一张：
    /// 在手牌里照 Rat Burglar 的偷法整张转手（RemoveForTrade + 换所属者 + 进手牌），
    /// 在牌库里走引擎抽指定牌的共享办法（Generic.DrawFrom，牌库转移带抽牌触发，近似）。
    /// 对手手里牌库里都没有本体了（已经用掉/弃掉）就什么都不偷。多张本体偷第一张。
    /// </summary>
    internal static class HarvesterOfEnvy
    {
        internal const int DbfId = 78405;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 9a39007747d1）。
        [LeagueCard("REV_011", 78405, Version = "9a39007747d1")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ConsumesHistory = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.PLAY_CARD) {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = new SelfCondition(PayloadRules.CopiedFromOpponent),
                SingleTask = new CustomTask((g, c, s, t, stack) => StealOriginal(g, c, (IPlayable)t))
            } };
        }

        private static void StealOriginal(Game g, Controller c, IPlayable played)
        {
            if (played == null || played.Zone == null) return;
            var opponent = c.Opponent;
            var original = opponent.HandZone.FirstOrDefault(p => p.Card.IsSameCardAs(played.Card));
            if (original != null)
            {
                // 手牌到手牌的整张转手（写法抄 Rat Burglar）。
                using (g.Facts.CardTransfer(original, opponent.Id, Zone.HAND))
                using (TemporaryRules.PreserveHandTransfer(original))
                {
                    if (original.OngoingEffect is Auras.AdaptiveCostEffect costEffect) costEffect.Remove();
                    opponent.HandZone.RemoveForTrade(original);
                    original.Controller = c;
                    original[GameTag.CONTROLLER] = c.PlayerId;
                    Generic.AddHandPhase(c, original);
                }
                return;
            }
            original = opponent.DeckZone.FirstOrDefault(p => p.Card.IsSameCardAs(played.Card));
            if (original != null) Generic.DrawFrom(c, opponent, original);
        }
    }
}
