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

        // 邪能枪弹（WW_0700p7，dbf 104455）：「造成$2点伤害。抽一张牌。每回合切换。」
        [LeagueCard("WW_0700p7", 104455, Version = "cfbe35426613")]
        internal static void ConfigureFelBullet(Card card) => Bullet(card, ComplexTask.Create(
            new DamageTask(2, EntityType.TARGET), new DrawTask(1)));
    }
}
