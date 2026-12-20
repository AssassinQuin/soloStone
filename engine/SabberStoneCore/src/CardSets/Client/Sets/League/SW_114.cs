using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Enums;
using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 强行透支（SW_114，dbf 64773）：1 费的萨满史诗法术，可交易（卡表行 TRADEABLE 1720），受法术伤害加成
    /// （卡表行 AFFECTED_BY_SPELL_POWER 370）。
    /// 卡表文本「<b>可交易</b> 解锁你<b>过载</b>的法力水晶，并造成等量的伤害。」
    /// 规则出处（Hearthstone Wiki 的 Overdraft 页，2026-12-20 下载原页读过）：备注「Overdraft will unlock both
    /// current and next turn overloaded mana crystals.」「Damage dealt will be calculated based on sum of Current
    /// and Next Turn overloaded mana crystals.」「Spell Damage increases the damage dealt…」——解锁的是本回合
    /// 锁住的与下回合欠的两处、伤害按两者之和、吃法术伤害；页面没有专门的备注一节。
    /// 行为与核心版完全一致（同一张卡的两个印刷，dbf 64773 对 102207）：解锁与伤害直接复用 CORE_SW_114 的
    /// Overdraft.Configure（要求指定一个目标 REQ_TARGET_TO_PLAY，解锁后对目标造成「锁住 + 欠」之和的伤害，
    /// 伤害带法术伤害加成，没有过载时按 0 结算）。交易是引擎的 TradeCardTask（卡表标签认出可交易），本卡不另写。
    /// </summary>
    internal static class OverdraftWild
    {
        internal const int DbfId = 64773;

        [LeagueCard("SW_114", DbfId, Version = "9ec383f6fcc8")]
        internal static void Configure(Card card) => Overdraft.Configure(card);
    }
}
