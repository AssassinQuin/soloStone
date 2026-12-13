using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 斩星巨刃（GDB_726，dbf 110573）：3 费 3/2 的圣骑士稀有武器。卡表文本「战吼，亡语：在本局对战中，你的圣契牌的法力值消耗减少（1）点。」
    /// 规则出处（Hearthstone Wiki 的 Interstellar Starslicer 页，2026-12-13 下载原页读过）：卡面「Battlecry and Deathrattle: Reduce the
    /// Cost of your Librams by (1) this game.」；页面的完整标签是「CLASS=5 RARITY=3 CARDTYPE=7 COLLECTIBLE=1 COST=3 ATK=3 BATTLECRY=1
    /// DEATHRATTLE=1 HEALTH=2」；版本是补丁记录的最后一条「Patch 31.0.3.212031 (2024-11-21): Now has 3 attack (Up from 2). Now has 2
    /// durability (Down from 3).」。页面没有备注一节。
    /// 效果是战吼和亡语各给自己挂一张附魔 GDB_726e（和奥尔多侍从 BT_020 的附魔同一条规则，FamilyRules.CostLess）：
    /// 武器被打出来减 1，耐久用完或者被换掉的时候再减 1，两张叠起来减 2。
    /// </summary>
    internal static class InterstellarStarslicer
    {
        internal const string Enchant = "GDB_726e";

        [LeagueCard("GDB_726", 110573, Version = "309ae121d2f3")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                PowerTask = new AddEnchantmentTask(Enchant, EntityType.CONTROLLER),
                DeathrattleTask = new AddEnchantmentTask(Enchant, EntityType.CONTROLLER)
            };
        }

        // 星际圣契附加效果（GDB_726e，dbf 110574，斩星巨刃的附魔）：卡表文本「Your Librams cost (1) less this game.」
        [LeagueCard("GDB_726e", 110574, Version = "fa47a2681b43")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Aura = FamilyRules.CostLess(CardFamily.Libram, 1) };
        }
    }
}
