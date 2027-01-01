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

        // 自然枪弹（WW_0700p5，dbf 103478）：「造成$2点伤害。发现一张法术牌。每回合切换。」
        [LeagueCard("WW_0700p5", 103478, Version = "ce9c46c68297")]
        internal static void ConfigureNatureBullet(Card card) => Bullet(card, ComplexTask.Create(
            new DamageTask(2, EntityType.TARGET), new DiscoverTask(DiscoverType.SPELL)));
    }
}
