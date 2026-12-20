using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 邪恶入骨（AV_285，dbf 70107）：「造成 $5 点伤害，随机分配到所有敌方随从身上。在本回合可以重复使用。」
    /// 随机分配照引擎现成的分摊小块（SplitHits）：5 点各成 1 点的伤害，每一发随机挑一个敌方随从
    /// （可互动的），每发之间结算死亡。卡表带 ImmuneToSpellpower，不吃法强。
    /// 「重复使用」照女巫的 brew 的写法：结算完把一张 GHOSTLY 的复制放进手牌，回合结束时引擎把它弃掉。
    /// 手牌满了复制进不去，这一回合就不再有下一张。
    /// </summary>
    internal static class FullBlownEvil
    {
        internal const int DbfId = 70107;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 d6cfc6cb3f7b）。
        [LeagueCard("AV_285", 70107, Version = "d6cfc6cb3f7b")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = ComplexTask.Create(
                SplitHits.Inline(5, ComplexTask.DamageRandomTargets(1, EntityType.OP_MINIONS, 1), deathProcessing: true),
                new CustomTask((g, c, s, t, k) => {
                    if (c.HandZone.IsFull) return;
                    var echo = Entity.FromCard(c, s.Card, new EntityData { { GameTag.GHOSTLY, 1 } }, c.HandZone);
                    echo[GameTag.DISPLAYED_CREATOR] = s.Id;
                    g.AuraUpdate();
                    g.GhostlyCards.Add(echo.Id);
                })) };
        }
    }
}
