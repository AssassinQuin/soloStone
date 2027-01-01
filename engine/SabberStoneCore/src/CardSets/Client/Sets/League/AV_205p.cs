using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class WildheartGuff
    {

        // 培育（AV_205p，dbf 66954）：2 费英雄技能，卡表文本「抉择：抽一张牌；或者获得一个空的法力水晶。」
        // （「Choose One - Draw a card; or Gain an empty Mana Crystal.」）。选项牌照卡面的顺序在这里声明（card.ChooseOneOptions，
        // 联赛里第一张这样写的抉择牌）：引擎给技能位上的技能列出两个分支，用了哪一个就结算哪一张选项牌。
        [LeagueCard("AV_205p", 66954, Version = "71ff031b56ed")]
        internal static void ConfigureNurture(Card card)
        {
            card.Implemented = true;
            card.Power = new Power();
            card.ChooseOne = true;
            card.ChooseOneOptions = new[] { ValleyRoot, IceBlossom };
        }
    }
}
