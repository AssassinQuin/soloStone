using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 小丑鱼（TID_004，dbf 75589）：3 费 3/2 的萨满普通鱼人随从，卡表文本「战吼：你的下两张鱼人牌的法力值消耗减少（2）点。」
    /// 战吼往控制者身上挂一张 TID_004e（2 充能，计数在 TAG_SCRIPT_DATA_NUM_1）：它的手牌光环把 TID_004e2「减 2 费」
    /// 带到手牌里的每张鱼人牌上；每打出一张己方鱼人牌消耗一格充能（自己的那次出牌不算），用完把附魔撤掉。
    /// </summary>
    internal static class Clownfish
    {
        internal const int DbfId = 75589;

        [LeagueCard("TID_004", DbfId, Version = "f9cd57e90081")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) =>
                Generic.AddEnchantmentBlock(g, Cards.FromId("TID_004e"), (IPlayable)s, c, 2)) };
        }
    }
}
