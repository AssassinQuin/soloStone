using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 小型法术欧珀石（TOY_645，dbf 104518）：2 费法术石。「抽一张牌。
    /// （用你的英雄攻击2次后升级。）」升两级：欧珀石抽 2 张、大型欧珀石抽 3 张
    /// （卡表里的 TOY_645t / TOY_645t1）。近似的搭法（同憎恨之翼）：引擎没有手牌升级机制，
    /// 进度记在牌上（TAG_SCRIPT_DATA_NUM_1：还在手牌/牌库里时，每次己方英雄攻击加一，
    /// 触发激活方式同炉底燃料的弃牌监听），施放那一刻按进度定档：
    /// 攻满 4 次（各升了一级）抽 3 张、攻满 2 次抽 2 张、否则抽 1 张。牌本身不变形。
    /// </summary>
    internal static class LesserOpalSpellstone
    {
        internal const int DbfId = 104518;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 f3bcbc820e6f）。
        [LeagueCard("TOY_645", 104518, Version = "f3bcbc820e6f")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = new CustomTask((g, c, s, t, k) => {
                    // 等级 1/2/3 → 一张/两张/三张。
                    int progress = s[GameTag.TAG_SCRIPT_DATA_NUM_1];
                    new DrawTask(progress >= 4 ? 3 : progress >= 2 ? 2 : 1).Process(g, c, s, t, k);
                }),
                Trigger = new Trigger(TriggerType.AFTER_ATTACK) {
                    TriggerActivation = TriggerActivation.HAND_OR_DECK,
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = new CustomTask((g, c, s, t, k) => s[GameTag.TAG_SCRIPT_DATA_NUM_1]++)
                }
            };
        }
    }
}
