using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class Metamorphosis
    {

        // 恶魔轰击的两张印刷（行进了 tokens.txt，2026-12-19 从构造定义转正规登记）：剩两次的 TOY_400t6p、
        // 剩一次的 TOY_400t6p2；UsesLeft 初值随各自的定义走。
        [LeagueCard("TOY_400t6p", BlastDbfId, Version = "17fc0e7d6091")]
        internal static void ConfigureBlast(Card card)
        {
            card.Implemented = true;
            card.Tags[UsesLeft] = 2;
            // 邪能冲击要目标（敌方角色）：生成的 overlay 行不带需求标签，这里声明，Options 才会逐目标列任务。
            card.SetPlayRequirements(new Dictionary<PlayReq, int>
            {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 },
                { PlayReq.REQ_ENEMY_TARGET, 0 }
            });
            card.Power = new Power { PowerTask = new CustomTask(Blast) };
        }

    }
}
