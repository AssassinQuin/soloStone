// 艾雅，玉莲帮主（JAIL_504）在开局声明后手，战吼替换幸运币。
using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class AyaLotusKingpin
    {

        [LeagueCard("JAIL_504", 125989, StandardModule = true)]
        internal static void Configure(Card card)
        {
            Mark(card);
            StartOfGameRules.DeclareSecond(card);
            card.ExcludedFromGeneration = true; // 生成排除：客户端 tag 2936（Counterfeit 挑选特殊卡不生成）。
            card.Entourage = new[] { "JAIL_504t", "JAIL_504t2", "JAIL_504t3", "JAIL_504t3p" };
            card.Power = new Power { PowerTask = new DecisionBattlecryTask("client/JAIL_504/v1",
                new DiscoverThenContinueTask("JAIL_504t", "JAIL_504t2", "JAIL_504t3"),
                new CustomTask((g,c,s,t,stack) => {
                    var chosen = stack.Playables.Last().Card;
                    c[PayloadRules.CoinReplacement] = chosen.AssetId;
                    foreach (var held in c.HandZone.ToArray()) PayloadRules.ReplaceCoin(held);
                    for (int i = 0; i < 3; i++) Generic.DrawCard(c, chosen);
                })) };
        }
    }
}
