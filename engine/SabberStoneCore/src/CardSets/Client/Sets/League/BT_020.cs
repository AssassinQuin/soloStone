using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 奥尔多侍从（BT_020，dbf 56445）：1 费 1/3 的圣骑士普通德莱尼。卡表文本「战吼：在本局对战中，你的圣契牌的法力值消耗减少（1）点。」
    /// 规则出处（Hearthstone Wiki 的 Aldor Attendant 页，2026-12-13 下载原页读过）：卡面「Battlecry: Reduce the Cost of your Librams
    /// by (1) this game.」；页面的完整标签是「CLASS=5 RARITY=1 COST=1 CARDTYPE=4 ATK=1 COLLECTIBLE=1 HEALTH=3 BATTLECRY=1 CARDRACE=2」；
    /// 版本是补丁记录的最后一条「Patch 31.0.0.210009 (2024-10-29): Minion type is now Draenei (previously: no minion type).」。页面没有备注一节。
    /// 效果是战吼给自己挂附魔 BT_020e：它的光环管手牌和牌库（FamilyRules.CostLess），只落在圣契上，没有撤销条件，
    /// 所以本局对战一直在，随从死了也在，后来拿到的圣契也减。圣契是牌族，卡在自己的文件里申报（Actions/FamilyRules.cs）。
    /// </summary>
    internal static class AldorAttendant
    {
        internal const string Enchant = "BT_020e";

        [LeagueCard("BT_020", 56445, Version = "8a1e8c09d6ec")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new AddEnchantmentTask(Enchant, EntityType.CONTROLLER) };
        }

        // 奥尔多侍从（BT_020e，dbf 57473）：卡表文本「Reduced Cost.」。本局对战中圣契费用减 1，手牌和牌库里。
        [LeagueCard("BT_020e", 57473, Version = "20e54ec310c8")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Aura = FamilyRules.CostLess(CardFamily.Libram, 1) };
        }
    }
}
