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

        // 暗影枪弹（WW_0700p6，dbf 103479）：「造成$2点伤害。随机召唤一个法力值消耗为（3）的随从。每回合切换。」
        // 随机 3 费照引擎自己的随机随从任务加召唤（同阿曼苏尔的英雄视界 TTN_429t3；满场时 SummonTask 自己停）。
        [LeagueCard("WW_0700p6", 103479, Version = "02581d60dcf3")]
        internal static void ConfigureShadowBullet(Card card) => Bullet(card, ComplexTask.Create(
            new DamageTask(2, EntityType.TARGET),
            new RandomMinionTask(GameTag.COST, 3),
            new SummonTask()));
    }
}
