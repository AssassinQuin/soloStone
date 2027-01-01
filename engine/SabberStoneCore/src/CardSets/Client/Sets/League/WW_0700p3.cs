// 孤胆游侠雷诺（WW_0700）的战吼和雷诺的手枪，换英雄时先装填子弹。
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class RenoLoneRanger
    {

        // 火焰枪弹（WW_0700p3，dbf 103475）：「造成$2点伤害，再对所有敌方随从造成$1点伤害。每回合切换。」
        [LeagueCard("WW_0700p3", 103475, Version = "94fb61b8ce33")]
        internal static void ConfigureFireBullet(Card card) => Bullet(card, ComplexTask.Create(
            new DamageTask(2, EntityType.TARGET), new DamageTask(1, EntityType.OP_MINIONS)));
    }
}
