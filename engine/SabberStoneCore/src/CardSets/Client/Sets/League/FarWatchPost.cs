using SabberStoneCore.Actions;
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
    /// 前沿哨所（BAR_074）：「无法攻击。在你的对手抽一张牌后，使其法力值消耗增加（1）点（最高不超过 10 点）。」
    /// 「无法攻击」来自定义里的 CANT_ATTACK 标签（facts）。抽牌的税照窥密者阿拉巴斯特的写法
    /// （TriggerType.DRAW + ENEMY，事件目标是抽到的那张牌）：抽到且进了手牌、费用不到 10 的，挂一张
    /// +1 费用的附魔（BAR_074e「被发现了！」）。上限在触发时按当前费用判；每张抽到的牌每多一次触发
    /// （多张哨所）各挂各的附魔。抽到却没进手（手牌满烧掉）的不动。
    /// </summary>
    internal static class FarWatchPost
    {
        internal const int DbfId = 62583;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 37733b9dc009）。
        [LeagueCard("BAR_074", 62583, Version = "37733b9dc009")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.DRAW) {
                TriggerSource = TriggerSource.ENEMY,
                SingleTask = new CustomTask((g, c, s, t, k) => {
                    if (t is Playable drawn && drawn.Zone == drawn.Controller.HandZone && drawn.Cost < 10)
                        Generic.AddEnchantmentBlock(g, Cards.FromId("BAR_074e"), (IPlayable)s, drawn);
                }) } };
        }

        // 被发现了！（BAR_074e）：这张牌的费用 +1。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 88ba38a1642e）。
        [LeagueCard("BAR_074e", 65555, Version = "88ba38a1642e")]
        internal static void ConfigureTax(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.AddCost(1)) };
        }
    }
}
