using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 苏打火山（TOY_500）：「吸血。造成 $10 点伤害，随机分配到所有随从身上。过载：（1）」
    /// 卡表 mechanics 有 ImmuneToSpellpower，不吃法强。10 点走引擎的分裂配方（照奥术飞弹：
    /// SplitHits 逐点循环 + ComplexTask.DamageRandomTargets 的 IsNotDead 过滤），每点 1 点伤害、
    /// 逐点结死亡——分中途死掉的随从立刻出池，后面的点数落在还活着的随从身上；吸血由
    /// DamageTask 自己结（卡上的 LIFESTEAL 标签，每段按实际伤害回血）。过载（1）在卡表标签里。
    /// </summary>
    internal static class BakingSodaVolcano
    {
        internal const int DbfId = 103079;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 e8cd4e93096a）。
        [LeagueCard("TOY_500", 103079, Version = "e8cd4e93096a")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = SplitHits.Inline(10,
                    ComplexTask.DamageRandomTargets(1, EntityType.ALLMINIONS, 1),
                    deathProcessing: true)
            };
        }
    }
}
