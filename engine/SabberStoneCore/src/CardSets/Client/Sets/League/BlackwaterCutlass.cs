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
    /// 黑水弯刀（DED_004）：「可交易。在你交易此牌后，使你手牌中的一张法术牌的法力值消耗减少（1）点。」
    /// 交易本身是引擎自带的机制（TradeCardTask，看卡牌数据里的可交易标签）；「在你交易此牌后」的那一下
    /// 是引擎的交易后触发（Actions/TradeRules.cs，出处是 Hearthstone Wiki 的 Tradeable 页备注：交易走完
    /// 以后被交易的实体带着附魔回牌库）：交易走完，被交易的弯刀在牌库里跑自己的任务，把你手牌中的一张
    /// 法术牌的法力值消耗减少（1）点——「一张」按随机读（Blackwater Cutlass 页 2026-12-13 下载读过，
    /// 页面没有 Notes，卡面的机制标签里带着 Random），减费是永久的费用修正（CostRules.AddModifier，
    /// 和解读手相 DMF_187 同一个办法）。手里没有法术就什么都不发生。
    /// </summary>
    internal static class BlackwaterCutlass
    {
        internal const int DbfId = 65597;

        // 交易后的减费：手牌里的一张（随机的）法术减 1 费；被交易的弯刀自己这时在牌库里，减不到它头上
        // （它是武器，也不是法术）。
        private static readonly ISimpleTask ReduceASpell = new CustomTask((g, c, s, t, k) => {
            var spells = c.HandZone.Where(p => p.Card.Type == CardType.SPELL).ToArray();
            if (spells.Length == 0) return;
            CostRules.AddModifier((Playable)spells[g.Random.Next(spells.Length)], EffectOperator.SUB, 1);
        });

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 f2cfdea323be）。
        [LeagueCard("DED_004", 65597, Version = "f2cfdea323be")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.AfterTradeTask = ReduceASpell;
        }
    }
}
