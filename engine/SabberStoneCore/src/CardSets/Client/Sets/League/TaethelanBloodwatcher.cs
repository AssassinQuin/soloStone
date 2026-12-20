using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 泰瑟兰·血望者（WW_430，dbf 101880）：5 费随从。「你的套牌之外的牌法力值消耗减少（4）点
    /// （但不能少于1点）。」手牌光环（活着才在）：条件是「对局历史事实里查不到它是开局牌库的牌，
    /// 且牌面费用不小于 5」。第二个条件是近似：引擎的费用效果没有「不低于 1」的下限（费用效果只有
    /// 加减乘设和上限，见 Enchants.EffectOperator），无条件地 -4 会把 1-4 费的生成牌减到 0 费，
    /// 贪心自对弈里 0 费的敲响警钟（GIL_145，回响牌）会无限循环；文本的本意是这类牌降到 1 费。只作用于手牌
    /// 也是近似：文本说的是所有牌。见汇报。
    /// </summary>
    internal static class TaethelanBloodwatcher
    {
        internal const int DbfId = 101880;

        /// <summary>套牌之外的牌：对局历史的初始牌库里没有它（或起源未知），且牌面费用不小于 5
        /// （近似，见类注释——没有下限机制时，先不减便宜牌）。</summary>
        internal static readonly SelfCondition NotStartedInDeck = new SelfCondition(p =>
            p.Game.HistoryFacts.Query.KnownOrigin(p.Id, p.Controller.Id) != true && p.Card.Cost >= 5);

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 b9bb559eaf64）。
        [LeagueCard("WW_430", 101880, Version = "b9bb559eaf64")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Aura = new Auras.Aura(AuraType.HAND, Effects.ReduceCost(4)) {
                Condition = NotStartedInDeck,
                Restless = true
            } };
        }
    }
}
