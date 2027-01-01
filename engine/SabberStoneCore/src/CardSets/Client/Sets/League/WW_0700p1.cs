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

        // 奥术枪弹（WW_0700p1，dbf 103473）：「造成$2点伤害。复原2个法力水晶。每回合切换。」复原走引擎自己的
        // EffectContext.RefreshMana（同雷霆绽放 SCH_427）：技能花掉的 2 个正好回来。
        [LeagueCard("WW_0700p1", 103473, Version = "925a90244eab")]
        internal static void ConfigureArcaneBullet(Card card) => Bullet(card, ComplexTask.Create(
            new DamageTask(2, EntityType.TARGET),
            new CustomTask((g, c, s, t, k) => new EffectContext(g, c.Id, s.Id, t?.Id, k).RefreshMana(2))));
    }
}
