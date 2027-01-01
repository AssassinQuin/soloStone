// 超脱（AV_315）单卡行为文件：目标伤害 + 荣誉击杀召唤 3/3 的新复制（附魔 AV_315e2 运行时构造登记）。
// 挂钩点：LeagueCardAttribute 自动登记；荣誉击杀判定在 Character.TakeDamage（Actions/HonorableKillRules）。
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
    /// 超脱（AV_315，dbf 67759）：3 费牧师普通圣光法术。
    /// 卡面文本「对一个随从造成$3点伤害。荣誉消灭：召唤该随从的一个3/3的新的复制。」。
    /// 规则出处（Hearthstone Wiki 的 Deliverance 页，下载原页读过）：页面无 Rulings，按卡面文本实现。
    /// 读法：伤害走 DamageTask（$3 吃法强），只能指定随从（REQ_TARGET_TO_PLAY + REQ_MINION_TARGET）。
    /// 荣誉击杀任务在伤害结算处判定（HonorableKillRules）：正好打死、在来源控制者的回合；任务收到的
    /// t 还在场上（死亡结算在后），从它当时随从的卡牌定义建一个全新实体召进自己场面（不带伤害与增益，
    /// 卡牌自带的亡语照卡走），满场不召；3/3 走救赎（AV_315e2，dbf 67869，本树 facts 无行）的攻/血
    /// SET 附魔——被沉默回到复制前卡牌的原值，与官方附魔读法一致。
    /// </summary>
    internal static class Deliverance
    {
        /// <summary>救赎的卡牌 ID：本树 facts 无任何可装载行（dbf 67869 只在零售源表），运行时构造+注册面登记。</summary>
        internal const string SalvationId = "AV_315e2";
        internal const int SalvationStats = 3;

        [LeagueCard("AV_315", 67759, Version = "a685df765432")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            // AV_315e2 运行时构造（本树 facts 无行，[LeagueCard] 会因 HasCardTableRow 无行可钉而不可用）：
            // Configure 期经 Cards.DeclareRuntimeDefinition 登进卡表——快照按 FromId 短路、ContinuationRegistry
            // 构造遍历才能键它 Power 图里的委托（REV_316e 的同一条）。
            Cards.DeclareRuntimeDefinition(Salvation = BuildSalvation());
            card.Power = new Power { PowerTask = new DamageTask(3, EntityType.TARGET, true) };
            // 荣誉击杀：这一下刚好打死目标就召一个 3/3 的新复制（HonorableKillRules 判定，任务由结算处入队）。
            card.HonorableKillTask = new CustomTask((g, c, s, t, k) =>
            {
                if (!(t is Minion dead) || c.BoardZone.IsFull) return;
                var copy = Entity.FromCard(c, dead.Card,
                    new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id }) as Minion;
                if (copy == null) return;
                Generic.SummonBlock(g, copy, -1, s);
                Generic.AddEnchantmentBlock(g, Salvation, (IPlayable)s, copy);
            });
        }

        // 构造救赎（AV_315e2，dbf 67869，零售卡表行「Attack and Health set to 3.」）：本树 facts 无行，
        // 按行值在本文件构造，Configure 期经 Cards.DeclareRuntimeDefinition 登进卡表；league 行落地后
        // 换成正规的 [LeagueCard] 单卡文件登记。
        private static Card Salvation { get; set; }

        private static Card BuildSalvation()
        {
            var raw = new[] {
                new Tag(GameTag.CARDTYPE, (int)CardType.ENCHANTMENT),
                new Tag(GameTag.COLLECTIBLE, 0),
                new Tag(GameTag.CARDNAME, "Salvation"),
                new Tag(GameTag.CARDTEXT, "Attack and Health set to 3.")
            };
            var enchant = new Card(SalvationId, 67869, raw, new Dictionary<PlayReq, int>(),
                System.Array.Empty<string>(), System.Array.Empty<Tag>());
            enchant.Power = new Power {
                Enchant = new Enchant(Effects.SetAttack(SalvationStats), Effects.SetMaxHealth(SalvationStats))
            };
            enchant.Implemented = true;
            return enchant;
        }
    }
}
