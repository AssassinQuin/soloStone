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

        // 神圣枪弹（WW_0700p4，dbf 103476）：「造成$2点伤害。随机使一个友方随从获得+2/+2。每回合切换。」
        // 随机一个友方随从照引擎的写法（RandomTask 放进栈，附魔发给栈里的；场上没有友方随从时栈是空的，什么都不发生）。
        [LeagueCard("WW_0700p4", 103476, Version = "71cd6754a281")]
        internal static void ConfigureHolyBullet(Card card) => Bullet(card, ComplexTask.Create(
            new DamageTask(2, EntityType.TARGET),
            new RandomTask(1, EntityType.MINIONS),
            new AddEnchantmentTask(HolyBuff, EntityType.STACK)));
    }
}
