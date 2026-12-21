using System.Collections.Generic;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 末日仪式（Story_09_RitualofDoom）：「消灭一个友方随从。如果你有 5 个或更多随从，召唤一个 5/5 恶魔。」
    /// 「有 5 个或更多」数的是结算时的场面，被消灭的那个也算在内，所以先记数、再消灭。恶魔是衍生 CS3_002t。
    /// </summary>
    internal static class RitualOfDoom
    {
        internal const int DbfId = 75921;
        internal const string DemonId = "CS3_002t";

        // 照记录 game-2026_12_16_19_43_12-26 第 45 步修落位：一号玩家 7 个随从（满板）打出 CS3_002、
        // 指向 0/2 的主菜 VAC_533t——销毁后实体还占着战场区，不先结死一次，召唤会被引擎 SummonTask 的 IsFull
        // 拦下，恶魔凭空少一只（引擎只消灭没召唤，第 6 格空着；记录里恶魔 CS3_002t 5/5 坐主菜原来的第 6 格，
        // 其后第 7 格的显眼诱饵 CATA_490 纹丝不动）。所以 DestroyTask 带强制死亡结算，恶魔再进板；落位照记录
        // 是被消灭那只的格子：死亡结算给死者盖 LastBoardPosition，走 SummonSide.NUMBER（Number-1）落进去。
        // 主菜的亡语（对手从牌库召唤一只）随这一场死亡结算先走，记录里两笔都齐。
        [LeagueCard("Story_09_RitualofDoom", 75921, Version = "cd3f9cc54794")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_FRIENDLY_TARGET, 0 }, { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
            });
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new CustomTask((g, c, s, t, stack) => stack.Number = c.BoardZone.MinionCount),
                    new DestroyTask(EntityType.TARGET, forcedDeathPhase: true),
                    new CustomTask((g, c, s, t, stack) => {
                        if (stack.Number < 5) return;
                        var dead = t as Minion;
                        if (dead != null && dead.LastBoardPosition >= 0)
                        {
                            stack.Number = dead.LastBoardPosition + 1;
                            new SummonTask(SummonSide.NUMBER, Cards.FromId(DemonId)).Process(g, c, s, t, stack);
                        }
                        else
                            new SummonTask(SummonSide.DEFAULT, Cards.FromId(DemonId)).Process(g, c, s, t, stack);
                    }))
            };
        }
    }
}
