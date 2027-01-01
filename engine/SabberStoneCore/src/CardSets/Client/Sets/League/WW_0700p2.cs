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

        // 冰霜枪弹（WW_0700p2，dbf 103474）：「造成$2点伤害。获得$d4点护甲值。每回合切换。」
        [LeagueCard("WW_0700p2", 103474, Version = "9ce41c5c4132")]
        internal static void ConfigureFrostBullet(Card card) => Bullet(card, ComplexTask.Create(
            new DamageTask(2, EntityType.TARGET), new ArmorTask(4)));
    }
}
