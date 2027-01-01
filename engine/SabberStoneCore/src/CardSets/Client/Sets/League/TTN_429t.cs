using System;
using System.Collections.Generic;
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
    internal static partial class AmanThul
    {

        // 塑造星辰（TTN_429t，dbf 97105）：「选择一个非泰坦随从。召唤一个它的复制，并使其获得 +2/+2。」
        // 复制走引擎自己的 Generic.Copy（照幕后写生人的同款效果；泰坦不是合法目标：列技能的目标时就不列泰坦，
        // SourceTargetingPredicate 在 Controller.Options 里判，任务里再挡一道）；+2/+2 是上游的 TTN_429e 附魔。
        [LeagueCard("TTN_429t", 97105, Version = "aaf652633a32")]
        internal static void ConfigureStars(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                [PlayReq.REQ_TARGET_TO_PLAY] = 0, [PlayReq.REQ_MINION_TARGET] = 0, [PlayReq.REQ_TARGET_IF_AVAILABLE] = 0 });
                // 「非泰坦随从」：目标里不列泰坦（2772 是 TITAN 的标签号），阿曼苏尔自己也在其内。
                card.SourceTargetingPredicate = (source, target) => target is Minion m && m.Card[(GameTag)2772] == 0;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                if (!(t is Minion original) || original[(GameTag)2772] != 0   // 2772 是 TITAN 的标签号（枚举里没有名字）
                    || original.Zone != original.Controller.BoardZone || c.BoardZone.IsFull) return;
                Generic.Copy(c, s, original, Zone.PLAY, preserveBoardMinionState: true,
                    initialize: copy => Generic.AddEnchantmentBlock(g, Cards.FromId(Power), (IPlayable)s, copy));
            }) };
        }
    }
}
