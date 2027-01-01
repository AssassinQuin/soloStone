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
    /// <summary>
    /// 阿斯塔洛·血誓（RLK_222，dbf 86626）：2 费 2/2。「战吼：将护卫阿斯塔洛置入你的手牌。法力渴求（5）：造成2点伤害。」
    /// 卡面上「战吼：加牌」与「法力渴求（X）：效果」是两句：战吼句只管加牌（会被「战吼触发两次」翻倍），
    /// 法力渴求句经 KeywordRules.DeclareManathirstPlay 登记、单跑一次（实测口径见 KeywordRules 的注释）。
    /// 带目标的那一半：渴求没满足时这张牌没有目标（卡面上不出箭头），所以配「有目标才要目标」
    /// （REQ_TARGET_IF_AVAILABLE）加 KeywordRules.ManathirstTarget；渴求满足时和普通的可选目标一样，有合法目标就必须选。
    /// </summary>
    internal static partial class AstalorBloodsworn
    {
        [LeagueCard("RLK_222", 86626, Version = "e5f32fd6ed7f")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 } });
            KeywordRules.ManathirstTarget(card, 5);
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                var ctx = new EffectContext(g, c.Id, s.Id, t?.Id, k);
                ctx.AddToHand("RLK_222t1");
            }) };
            KeywordRules.DeclareManathirstPlay(card, new CustomTask((g, c, s, t, k) => {
                if (t is ICharacter target && KeywordRules.Manathirst(c, 5))
                    new EffectContext(g, c.Id, s.Id, target.Id, k).Damage(target.Id, 2);
            }));
        }
    }
}
