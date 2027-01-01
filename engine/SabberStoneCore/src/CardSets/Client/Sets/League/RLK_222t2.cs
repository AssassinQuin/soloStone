// 阿斯塔洛三段链（RLK_222/t1/t2）：法力渴求判定走 Actions/KeywordRules，RLK_222/t1 的法力渴求行经
// KeywordRules.DeclareManathirstPlay 登记，随打出单跑一次（战吼翻倍不乘它）。
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enchants;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class AstalorBloodsworn
    {

        // 火焰使者阿斯塔洛（RLK_222t2）：8 费 8/8。「战吼：随机使所有敌人受到7点伤害。法力渴求（10）：改为14点。」
        [LeagueCard("RLK_222t2", 90948, Version = "26f0adecf3f2")]
        internal static void ConfigureFlamebringer(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => SplitHits.Inline(
                KeywordRules.Manathirst(c, 10) ? 14 : 7,
                ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 1), deathProcessing: true).Process(g, c, s, t, k)) };
        }
    }
}
