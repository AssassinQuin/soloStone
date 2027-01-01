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

        // 雷诺的手枪（WW_0700p，dbf 103472）：「发射当回合的魔法枪弹！」2 费英雄技能，自己没有效果可点，英雄牌打出时它先就位。
        // 它也带着切换的触发：手枪留在技能位上过了回合（英雄牌的任务没有跑到），回合结束时同样换上一颗子弹。
        [LeagueCard("WW_0700p", 103472, Version = "ef20563a4614")]
        internal static void ConfigureHandcannon(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = SwappingHeroPowerRules.EachTurn(Bullets) };
        }
    }
}
