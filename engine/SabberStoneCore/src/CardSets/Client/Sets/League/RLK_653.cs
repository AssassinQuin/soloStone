using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 感染的食尸鬼（RLK_653，dbf 85048）：5 费 5/4 的中立稀有随从，亡灵。卡表文本「亡语：随机使一个友方随从获得
    /// 「亡语：召唤一个感染的食尸鬼。」」
    /// 规则出处（Hearthstone Wiki 的 Infectious Ghoul 页，2026-12-14 下载原页读过）：卡面「Deathrattle: Give a random friendly
    /// minion "Deathrattle: Summon an Infectious Ghoul."」；补丁记录里没有卡面改动；页面没有备注一节。亡灵在定义标签里。
    /// 「随机一个友方随从」不算自己（它已经进了墓地）；场上没有别的随从就什么都不发生。
    /// 附魔「感染」（RLK_653e）带自己的亡语（摩拉格 JAIL_906e 同一条路：附魔卡的 DeathrattleTask 挂在被感染的随从身上，
    /// 它死时按本体 RLK_653 的定义召唤一个复制，满场即停）。
    /// </summary>
    internal static class InfectiousGhoul
    {
        internal const int DbfId = 85048;

        [LeagueCard("RLK_653", DbfId, Version = "90b76645bcc1")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                DeathrattleTask = new CustomTask((game, controller, source, target, stack) => {
                    var candidates = controller.BoardZone.Where(m => m != source).ToArray();
                    if (candidates.Length == 0) return;
                    Minion chosen = candidates[game.Random.Next(candidates.Length)];
                    if (candidates.Length > 1) game.OnRandomHappened(true);
                    Generic.AddEnchantmentBlock(game, Cards.FromId("RLK_653e"), (IPlayable)source, chosen);
                })
            };
        }

        // 感染（RLK_653e，dbf 86167）：「Deathrattle: Summon an Infectious Ghoul.」附魔的亡语：宿主死时召唤一个本体复制。
        [LeagueCard("RLK_653e", 86167, Version = "38e9b239d639")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                DeathrattleTask = new CustomTask((game, controller, source, target, stack) => {
                    if (controller.BoardZone.IsFull) return;
                    int position = EffectContext.DeathrattlePosition(controller, target);
                    Generic.SummonBlock(game, (Minion)Entity.FromCard(controller, Cards.FromId("RLK_653"),
                        new EntityData { { GameTag.DISPLAYED_CREATOR, source.Id } }), position, target);
                })
            };
        }
    }
}
