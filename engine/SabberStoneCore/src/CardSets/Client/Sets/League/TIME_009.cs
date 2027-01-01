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
    internal static partial class GelbinOfTomorrow
    {
        [LeagueCard("TIME_009", 119918, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            card.ExcludedFromGeneration = true; // 生成排除：客户端 tag 2936（Fabled 特殊卡不生成）。
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                foreach (var aura in c.DeckZone.OfType<Spell>().Where(a => a.IsAura)
                    .GroupBy(a => a.Card.Identity).Select(group => group.First()).Take(c.SecretZone.FreeSpace).ToArray())
                    AuraSpellRules.Install(aura);
            }) };
        }
    }
}
