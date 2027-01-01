using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class BrukanOfTheElements
    {

        // 总技能没有自己可点的效果（卡面文本「Call upon a different Element every turn!」说的就是切换）。
        // AV_258pt7 是卡表指向的技能：英雄牌打出时它先就位，战吼的收尾马上把它换成祈咒；万一带不出收尾
        // （英雄技能被禁的场合），它留在技能位上过了回合也会换，兜底的写法同雷诺的手枪。
        // AV_258p 是 wiki 标成 unused 的旧技能（「a temp Hero Power for visual representation only. It will be
        // immediately replaced once Bru'kan's Battlecry is resolved.」）：引擎从卡表标签装的是 AV_258pt7，这张进不了
        // 技能位；文本相同，兜底的触发相同。
        [LeagueCard("AV_258pt7", 82021, Version = "8c6a3873a22c")]
        internal static void ConfigureCommand(Card card) => Placeholder(card);
    }
}
