using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 护甲商贩（YOP_032，dbf 61970）：1 费 1/3 的中立稀有随从，卡表文本「战吼：使每个英雄获得4点护甲值。」
    /// 规则出处（Hearthstone Wiki 的 Armor Vendor 页，2026-12-20 下载原页读过）：卡面「Battlecry: Give 4 Armor
    /// to each hero.」；页面没有备注一节，补丁记录只有「Patch 19.4.0.71003 (2021-01-21): Added.」
    /// 两个英雄各得 4 点护甲：ArmorTask(4) 走自己的英雄、ArmorTask(4, opponent: true) 走对手的英雄
    /// （GainArmor 走引擎的护甲结算，两个任务共用战吼的来源）。
    /// </summary>
    internal static class ArmorVendor
    {
        internal const int DbfId = 61970;

        [LeagueCard("YOP_032", DbfId, Version = "f5e90c05c590")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = ComplexTask.Create(
                new ArmorTask(4),
                new ArmorTask(4, opponent: true)) };
        }
    }
}
