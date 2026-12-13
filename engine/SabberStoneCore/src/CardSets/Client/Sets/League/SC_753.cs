using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 光子炮台（SC_753，dbf 113168）：2 费的多职业普通法术（MULTIPLE_CLASSES 106），星灵。卡表文本「造成$3点伤害。如果此牌消灭一个随从，在本局对战中，你的星灵随从牌的法力值消耗减少（1）点。」
    /// 规则出处（Hearthstone Wiki 的 Photon Cannon 页，2026-12-13 下载原页读过）：卡面「Deal $3 damage. If this kills a minion, your
    /// Protoss minions cost (1) less this game.」；页面的完整标签是「RARITY=1 COST=2 CARDTYPE=5 COLLECTIBLE=1 PROTOSS=1 MINI_SET=1 1724=1
    /// MULTIPLE_CLASSES=106」；补丁记录只有一行「Patch 31.4.0.214839 (2025-01-21): Added.」。页面没有备注一节。
    /// 效果要一个目标（英雄和随从都行），伤害带法强。结算完看目标：是随从、并且死了，就给自己挂 SC_755e，它的光环落在手牌和
    /// 牌库里的星灵随从牌上，本局对战一直在。
    /// </summary>
    internal static class PhotonCannon
    {
        internal const string Reward = "SC_755e";

        [LeagueCard("SC_753", 113168, Version = "c46cebe99a91")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            FamilyRules.Declare(card, CardFamily.Protoss);
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                new DamageTask(3, EntityType.TARGET, true).Process(g, c, s, t, k);
                if (t is Minion dead && (dead.ToBeDestroyed || dead.Health <= 0))
                    new AddEnchantmentTask(Reward, EntityType.CONTROLLER).Process(g, c, s, null, k);
            }) };
        }

        // 灵能之力（SC_755e，dbf 113235，光子炮台的奖励）：卡表文本「Your Protoss minions cost (1) less this game.」
        [LeagueCard("SC_755e", 113235, Version = "9ff2fd85321a")]
        internal static void ConfigureReward(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Aura = FamilyRules.CostLess(CardFamily.Protoss, 1, CardType.MINION) };
        }
    }
}
