using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class BobTheBartender
    {

        // 刷新酒馆（BG31_BOBt3）：发现一张 3 费随从（普通发现，进手牌），回复 3 个法力水晶（当场回，不等发现答完）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 0a5edaa2bf53）。
        [LeagueCard("BG31_BOBt3", 117726, Version = "0a5edaa2bf53")]
        internal static void ConfigureRefresh(Card card)
        {
            Token(card);
            card.Power = new Power { PowerTask = ComplexTask.Create(
                new DiscoverTask(CardType.MINION, tagValueCriteria: (GameTag.COST, RelaSign.EQ, 3)),
                EffectContext.Task(ctx => ctx.RefreshMana(3))) };
        }
    }
}
