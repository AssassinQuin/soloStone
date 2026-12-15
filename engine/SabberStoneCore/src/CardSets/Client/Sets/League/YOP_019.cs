using System;
using System.Linq;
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
    /// 制造法力饼干（YOP_019，dbf 61957）：2 费法师奥术法术，卡表文本「将一张可以复原两个法力水晶的饼干
    /// 置入你的手牌。」
    /// 规则出处（Hearthstone Wiki 的 Conjure Mana Biscuit 页，2026-12-15 下载原页读过）：卡面即全部；
    /// 补丁记录里只有 20.0 给法术补奥术学派（卡表已有 SPELL_SCHOOL），行为没有改动，Notes 一节没有。
    /// 衍生物法力饼干（YOP_019t，dbf 61980）：0 费法术「复原两个法力水晶」。复原 = 本回合已花的法力减 2：
    /// 直接写 UsedMana、底 0（没花过就没有得复原，也不给超出上限的可花法力）。底为 0 的理由同
    /// <see cref="SabberStoneCore.Actions.Generic.ChangeManaCrystal"/> 里 UsedMana 的下限（活体法力
    /// 2026-12-14 修的那笔账）。
    /// </summary>
    internal static class ConjureManaBiscuit
    {
        internal const int DbfId = 61957;
        internal const int BiscuitDbfId = 61980;
        internal const string BiscuitId = "YOP_019t";

        [LeagueCard("YOP_019", DbfId, Version = "1c072edaa1fe")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                PowerTask = new CustomTask((game, controller, source, target, stack) => {
                    // 满手时进手的牌在路上烧掉（Generic.AddHandPhase 自己处理），所以饼干先造再进。
                    Generic.AddHandPhase(controller, Entity.FromCard(controller, Cards.FromId(BiscuitId)));
                })
            };
        }

        [LeagueCard(BiscuitId, BiscuitDbfId, Version = "dd98fc097984")]
        internal static void ConfigureBiscuit(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                PowerTask = new CustomTask((game, controller, source, target, stack) => {
                    controller.UsedMana = Math.Max(0, controller.UsedMana - 2);
                })
            };
        }
    }
}
