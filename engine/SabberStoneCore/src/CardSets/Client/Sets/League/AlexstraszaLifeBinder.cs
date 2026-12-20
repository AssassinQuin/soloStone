using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 生命的缚誓者阿莱克丝塔萨（LEG_CS3_031）：「战吼：选择一个角色。如果是友方角色，为其恢复
    /// #8点生命值；如果是敌方角色，对其造成8点伤害。」8 点都不吃法强（文本没有 $ 号），友敌在
    /// 结算时按目标的归属分流。
    /// </summary>
    internal static class AlexstraszaLifeBinder
    {
        internal const int DbfId = 113183;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 786a8e23a49f）。
        [LeagueCard("LEG_CS3_031", 113183, Version = "786a8e23a49f")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new System.Collections.Generic.Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
            card.Power = new Power {
                PowerTask = new CustomTask((g, c, s, t, k) => {
                    if (t == null) return;
                    if (t.Controller == c)
                        new HealTask(8, EntityType.TARGET).Process(g, c, s, t, k);
                    else
                        new DamageTask(8, EntityType.TARGET).Process(g, c, s, t, k);
                })
            };
        }
    }
}
