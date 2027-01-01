using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class RitualOfCthun
    {
        [LeagueCard("BE_726", 130281, StandardModule = true, Version = "960a897342ea")]
        internal static void Configure(Card card) {
            CthunRules.DeclareRitualSource(card);   // 技能走仪式共管：伤害源是它自己、吸血捕获、对局终止即停（CthunRules 的判别声明）
            ObjectiveRules.Declare(card, 2, CthunRules.ExternalAbility("client/BE_726/due/v1"));
        }
    }
}
