using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 邪恶低语（DMF_119，dbf 61648）：1 费术士法术。「弃掉你手牌中法力值消耗最低的牌。使你的所有随从获得+1/+1。」
    /// 规则出处（Hearthstone Wiki 的 Wicked Whispers 页，2026-12-15 下载原页读过）：卡面「Discard your lowest Cost card.
    /// Give your minions +1/+1.」；补丁记录只有两次——19.0.0（2020-11-12）加入、20.0.0（2021-03-25）补暗影学派，
    /// 行为没变过；页面没有备注一节。
    /// 读法：「法力值消耗最低」按打出那一刻的当前费用读（entity.Cost，被减过费就按减过的算）；
    /// 「平手取哪一张」页面没有写，按最自然的读法取手牌最靠左的一张（LINQ 的 OrderBy 是稳定排序，
    /// 同为最低费用时手牌里靠前的在先）；手牌空就只加 +1/+1。
    /// 弃牌走引擎的弃牌路径 Generic.DiscardBlock（弃牌触发照常发）；全体 +1/+1 挂附魔 DMF_119e（typed Effect，
    /// 沉默即散），在下面。这张是主动弃，弃牌触发（TriggerType.DISCARD）是别的卡监听的，照常发。
    /// </summary>
    internal static class WickedWhispers
    {
        internal const int DbfId = 61648;
        internal const string EnchantId = "DMF_119e";

        [LeagueCard("DMF_119", DbfId, Version = "46be24d4cc20")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                PowerTask = new CustomTask((game, controller, source, target, stack) => {
                    // 两句话按文本顺序结算：先弃、后加。
                    if (controller.HandZone.Count > 0)
                        Generic.DiscardBlock(controller, controller.HandZone.OrderBy(p => p.Cost).First());
                    foreach (var minion in controller.BoardZone.ToList())
                        Generic.AddEnchantmentBlock(game, Cards.FromId(EnchantId), (IPlayable)source, minion);
                })
            };
        }

        // 夜幕降临（DMF_119e，dbf 61883）：「+1/+1.」附魔，只作为本卡打出的附魔出现（typed Effect：ATK/HEALTH 各 ADD 1）。
        [LeagueCard("DMF_119e", 61883, Version = "072a1c94cc4e")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
        }
    }
}
