using System.Collections.Generic;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 库尔提拉斯教士（EX1_195，dbf 60068）：2 费 2/3 的牧师稀有随从，卡表文本「战吼：使一个友方随从获得+2生命值。」
    /// 目标按上游同类（破碎残阳祭司 EX1_019）：REQ_TARGET_IF_AVAILABLE + REQ_MINION_TARGET + REQ_FRIENDLY_TARGET，
    /// 有友方随从时必须选一个，没有就照常打出；附魔 EX1_195e 给目标 +2 生命。
    /// </summary>
    internal static class KulTiranChaplain
    {
        internal const int DbfId = 60068;

        [LeagueCard("EX1_195", DbfId, Version = "67ae9b1e377e")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 } });
            card.Power = new Power { PowerTask = new AddEnchantmentTask("EX1_195e", EntityType.TARGET) };
        }
    }
}
