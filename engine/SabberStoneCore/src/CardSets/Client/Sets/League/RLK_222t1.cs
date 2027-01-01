// 阿斯塔洛三段链（RLK_222/t1/t2）：法力渴求判定走 Actions/KeywordRules，RLK_222/t1 的法力渴求行经
// KeywordRules.DeclareManathirstPlay 登记，随打出单跑一次（战吼翻倍不乘它）。
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enchants;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class AstalorBloodsworn
    {

        // 护卫阿斯塔洛（RLK_222t1）：5 费 5/5。「战吼：将火焰使者阿斯塔洛置入你的手牌。法力渴求（8）：获得5点护甲值。」
        [LeagueCard("RLK_222t1", 90947, Version = "1bde70dc05d6")]
        internal static void ConfigureProtector(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                new EffectContext(g, c.Id, s.Id, t?.Id, k).AddToHand("RLK_222t2");
            }) };
            KeywordRules.DeclareManathirstPlay(card, new CustomTask((g, c, s, t, k) => {
                if (KeywordRules.Manathirst(c, 8)) new ArmorTask(5).Process(g, c, s, null, k);
            }));
        }
    }
}
