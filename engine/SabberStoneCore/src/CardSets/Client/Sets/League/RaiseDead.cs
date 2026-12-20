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
    /// <summary>
    /// 亡者复生（SCH_514）：「对你的英雄造成 $3 点伤害。将两个在本局对战中死亡的友方随从移回你的手牌。」
    /// 至少要有一个友方随从死过才打得出去（出牌条件和复活的 BRM_017 同一个）。死过的随从从对局历史事实里数
    /// （引擎的「本局死了几只」途径）：每一次死亡算一个候选，多于两个时随机抽两个（同一只死过两次就能抽到两次）；
    /// 不足两个就移回现有的个数。移回手牌的是这张牌的白板复本，按死亡时记下的定义建（复活类效果
    /// SummonRecordedDeath 同一个来源）：新实体、不带附魔，墓地里那个不动，照样算死过。手牌满时照抽牌的规矩烧掉。
    /// </summary>
    internal static class RaiseDead
    {
        internal const int DbfId = 59223;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 c7e66b9cf31c）。
        [LeagueCard("SCH_514", 59223, Version = "c7e66b9cf31c")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ConsumesHistory = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_FRIENDLY_MINION_DIED_THIS_GAME, 0 }
            });
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new DamageTask(3, EntityType.HERO, true),
                    new CustomTask((g, c, s, t, stack) => {
                        var deaths = g.HistoryFacts.Query.FriendlyDeaths(c.Id).ToArray();
                        if (deaths.Length > 2)
                        {
                            deaths = deaths.ChooseNElements(2, g.Random);
                            g.OnRandomHappened(true);
                        }
                        foreach (var death in deaths)
                            Generic.AddHandPhase(c, Entity.FromCard(c, death.Definition.ReadDefinition(),
                                new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id }));
                    }))
            };
        }
    }
}
