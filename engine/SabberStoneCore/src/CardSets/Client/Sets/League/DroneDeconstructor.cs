using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 无人机拆解器（TTN_860，dbf 98105）：1 费 1/2 机械。
    /// 「战吼：获取一张 1/1 并具有磁力和一项随机额外效果的火花机器人。」
    /// 额外效果的池子取卡表里同一族火花机器人的 8 个代币（TTN_719t..t7：圣盾、嘲讽、突袭、
    /// 风怒、剧毒、扰魔、复生、吸血，都是 1 费 1/1 磁力机械），随机抽一个进手牌，手牌满按规矩烧掉。
    /// </summary>
    internal static class DroneDeconstructor
    {
        internal const int DbfId = 98105;

        internal static readonly string[] Sparkbots = {
            "TTN_719t", "TTN_719t1", "TTN_719t2", "TTN_719t3",
            "TTN_719t4", "TTN_719t5", "TTN_719t6", "TTN_719t7"
        };

        /// <summary>上面 8 个火花机器人代币的卡表编号（顺序一一对应）。</summary>
        internal static readonly int[] SparkbotDbfIds = {
            97630, 97631, 97632, 97633, 97634, 97635, 97636, 97637
        };

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 0582fb9cfa6c）。
        [LeagueCard("TTN_860", 98105, Version = "0582fb9cfa6c")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = new CustomTask((g, c, s, t, k) => {
                    Card sparkbot = Cards.FromId(Sparkbots[g.Random.Next(Sparkbots.Length)]);
                    g.OnRandomHappened(true);
                    var entity = Entity.FromCard(c, sparkbot,
                        new EntityData { [GameTag.CREATOR] = s.Id, [GameTag.DISPLAYED_CREATOR] = s.Id }, c.SetasideZone);
                    Generic.AddHandPhase(c, entity);
                })
            };
        }
    }
}
