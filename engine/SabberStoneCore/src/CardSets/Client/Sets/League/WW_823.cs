using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 补水（WW_823，dbf 101054）：2 费德鲁伊普通法术，自然学派。卡表文本「恢复#7点生命值。<b>快枪：</b>复原两个法力水晶。」
    /// 治疗任意角色（REQ_TARGET_TO_PLAY），7 点不吃法强（卡面的 # 号）。快枪成立与否是引擎自己的判定
    /// （KeywordRules.Quickdraw：这张牌这一回合进的手牌，且这次是它自己在被打出），成立时
    /// EffectContext.RefreshMana(2) 复原两个水晶：把已用的法力减回去、不少于 0，不加水晶也不解锁过载
    /// （雷霆绽放 SCH_427 同一条路）。由效果施放的复制没有「打出」，快枪不成立（KeywordRules 的口径）。
    /// </summary>
    internal static class Rehydrate
    {
        [LeagueCard("WW_823", 101054, Version = "999912999d44")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
            card.Power = new Power {
                PowerTask = new CustomTask((g, c, s, t, k) => {
                    new HealTask(7, EntityType.TARGET).Process(g, c, s, t, k);
                    if (KeywordRules.Quickdraw((IPlayable)s))
                        new EffectContext(g, c.Id, s.Id, t?.Id, k).RefreshMana(2);
                })
            };
        }
    }
}
